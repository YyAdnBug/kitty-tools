// 设置 › App 快捷键在右边演示窗格里的画面（2026-12-18 右侧窗格推到全部页；骨架在 SettingsDemoPane.swift，共用小件在 PaneParts.swift）。
// 一小块桌面，前台是 Safari（真图标）的窗口；左下角按着的那个键（照「按哪个键」），旁边一圈走满「按住多久」，Safari 上面浮出它的
// 快捷键速查面板——照真面板的布局：顶上 App 图标、名字、多少个快捷键、搜索框，下面按菜单分栏（文件、编辑、显示、历史记录），
// 每行标题和右边对齐的一串符号。三行都是过程，停在行上循环演：按下去 → 那一圈走满 → 面板浮出来；关着「按住一个键叫出来」时
// 面板不出来、那里一圈虚线。一切是摆出来的：不读别的 App 的菜单、不听键盘、不写偏好；菜单项是写实的假内容。

import SwiftUI

struct AppShortcutsPane: View {
  let item: SettingsItem?
  /// 过程演到第几步（SettingsPaneCard 给）
  let step: Int
  @AppStorage(Prefs.appShortcutsHold) private var hold = true
  @AppStorage(Prefs.appShortcutsDelay) private var delay = 1000
  @AppStorage(Prefs.appShortcutsHoldKey) private var holdKey = ModifierTaps.Key.command.rawValue
  @Environment(\.accessibilityReduceMotion) private var reduceMotion

  enum Spot: Hashable { case panel, key, ring }

  private static let size = SettingsPaneCard.picture

  static func point(_ item: SettingsItem?) -> PanePoint {
    let delay = AppShortcuts.delay(
      UserDefaults.standard.object(forKey: Prefs.appShortcutsDelay) as? Int ?? 1000)
    let beats = [600, delay, 2400]
    return switch item {
    case .appShortcutsHold?:
      PanePoint(
        spot: Spot.panel, tag: "前台 App 的快捷键", note: "只按着这一个键不放，等一会儿弹出前台 App 菜单里的全部快捷键；松手收起。",
        beats: beats)
    case .appShortcutsKey?:
      PanePoint(
        spot: Spot.key, tag: "按哪个键", note: "⌘、⌥、⌃、⇧ 选一个；中文输入法里单按 ⇧ 会切中英文。", beats: beats)
    case .appShortcutsDelay?:
      PanePoint(
        spot: Spot.ring, tag: "按住多久", note: "按住这么久才弹出；平时按 ⌘C 这类组合时一闪而过，不会弹。", beats: beats)
    default:
      PanePoint(title: "App 快捷键现在的样子", note: "停在左边任意一行上，这里就指给你看它管的是哪一块。")
    }
  }

  /// 演到哪一步（没停在行上时画最后一步）
  private var phase: Int { item == nil ? 2 : min(step, 2) }

  private var key: ModifierTaps.Key { AppShortcuts.holdKey(holdKey) }

  var body: some View {
    ZStack(alignment: .topLeading) {
      PaneDesk()
      DockPreviewPaneShot(kind: .web, title: Text("Swift 6.2 新功能"))
        .frame(width: 196, height: 128)
        .offset(x: 30, y: 18)
        .paneDim(in: [])
      Group {
        if hold && phase >= 2 {
          panel.transition(.scale(scale: 0.96).combined(with: .opacity))
        } else if !hold {
          PaneGhost(radius: 9).frame(width: 232, height: 118)
        }
      }
      .paneSpot(Spot.panel)
      .offset(x: 12, y: 20)
      keycap
        .offset(x: 10, y: Self.size.height - 30)
    }
    .frame(width: Self.size.width, height: Self.size.height, alignment: .topLeading)
    .clipped()
    .animation(reduceMotion ? nil : Style.Motion.pop.curve, value: phase)
    .animation(reduceMotion ? nil : Style.Motion.settle.curve, value: [holdKey, "\(hold)"])
    .accessibilityHidden(true)
  }

  /// 按着的那个键，外面一圈走满「按住多久」
  private var keycap: some View {
    HStack(spacing: 5) {
      Text(verbatim: key.symbol)
        .font(.system(size: 11, weight: .medium))
        .frame(width: 24, height: 20)
        .background(
          RoundedRectangle(cornerRadius: 4, style: .continuous)
            .fill(Color(nsColor: .controlColor))
            .shadow(color: .black.opacity(0.25), radius: 0, y: 1)
        )
        .overlay(
          RoundedRectangle(cornerRadius: 4, style: .continuous).strokeBorder(
            Color(nsColor: .tertiaryLabelColor), lineWidth: 0.5)
        )
        .brightness(phase >= 0 && item != nil ? -0.08 : 0)
        // 按住那个键、那一圈和面板是同一件事：指着其中哪一块，另两块不淡
        .paneSpot(Spot.key, also: [Spot.panel, Spot.ring])
      ZStack {
        Circle().stroke(Color(nsColor: .tertiaryLabelColor), lineWidth: 1.6)
        Circle().trim(from: 0, to: phase >= 1 ? 1 : 0)
          .stroke(Style.brand, style: StrokeStyle(lineWidth: 1.6, lineCap: .round))
          .rotationEffect(.degrees(-90))
          .animation(.linear(duration: Double(AppShortcuts.delay(delay)) / 1000), value: phase)
      }
      .frame(width: 12, height: 12)
      .paneSpot(Spot.ring, also: [Spot.panel, Spot.key])
      Text(verbatim: DockPreviewTab.title(AppShortcuts.delay(delay)))
        .font(.system(size: 6.5, weight: .medium)).monospacedDigit().foregroundStyle(.secondary)
    }
    .padding(4)
    .background(.regularMaterial, in: RoundedRectangle(cornerRadius: 6, style: .continuous))
  }

  /// 一栏：菜单名，和几行「标题 · 快捷键」
  private static let columns: [[(Text, String)]] = [
    [
      (Text("文件"), ""), (Text("新建窗口"), "⌘N"), (Text("新建标签页"), "⌘T"),
      (Text("打开文件…"), "⌘O"), (Text("关闭标签页"), "⌘W"), (Text("编辑"), ""),
      (Text("撤销"), "⌘Z"),
    ],
    [
      (Text("拷贝"), "⌘C"), (Text("粘贴"), "⌘V"), (Text("全选"), "⌘A"), (Text("查找…"), "⌘F"),
      (Text("显示"), ""), (Text("显示边栏"), "⇧⌘L"), (Text("实际大小"), "⌘0"),
    ],
    [
      (Text("放大"), "⌘+"), (Text("重新载入页面"), "⌘R"), (Text("历史记录"), ""),
      (Text("返回"), "⌘["), (Text("前进"), "⌘]"), (Text("书签"), ""), (Text("添加书签…"), "⌘D"),
    ],
  ]

  private var panel: some View {
    let shape = RoundedRectangle(cornerRadius: 9, style: .continuous)
    return VStack(alignment: .leading, spacing: 6) {
      HStack(spacing: 5) {
        PaneAppIcon(bundle: "com.apple.Safari", symbol: "safari", color: .blue)
          .frame(width: 14, height: 14)
        Text(verbatim: AppIcons.name(for: "com.apple.Safari") ?? "Safari")
          .font(.system(size: 9, weight: .semibold))
        Text("\(86) 个快捷键").font(.system(size: 6.5)).foregroundStyle(.secondary).lineLimit(1)
        Spacer(minLength: 4)
        HStack(spacing: 2) {
          Image(systemName: "magnifyingglass").font(.system(size: 5.5))
          Text("点这里搜索").font(.system(size: 5.5)).lineLimit(1)
        }
        .foregroundStyle(.tertiary)
        .padding(.horizontal, 4)
        .frame(width: 58, height: 11, alignment: .leading)
        .background(Style.inputFill, in: RoundedRectangle(cornerRadius: 3, style: .continuous))
      }
      HStack(alignment: .top, spacing: 0) {
        ForEach(Self.columns.indices, id: \.self) { column in
          if column > 0 {
            Rectangle().fill(Color.primary.opacity(0.1)).frame(width: 0.5).padding(.horizontal, 4)
          }
          VStack(alignment: .leading, spacing: 0) {
            ForEach(Self.columns[column].indices, id: \.self) { index in
              line(Self.columns[column][index])
            }
          }
          .frame(width: 64)
        }
      }
      // 栏间那根线只跟着栏高，不把面板撑满
      .fixedSize(horizontal: false, vertical: true)
    }
    .padding(7)
    .frame(width: 232, alignment: .leading)
    .background(.regularMaterial, in: shape)
    .overlay(shape.hairlineBorder())
    .shadow(color: .black.opacity(0.25), radius: 8, y: 3)
  }

  /// 一行：菜单名（小标题）或「标题 · 快捷键」（修饰键次要色、主键主色）
  @ViewBuilder private func line(_ line: (Text, String)) -> some View {
    if line.1.isEmpty {
      line.0.font(.system(size: 5.5, weight: .semibold)).foregroundStyle(.tertiary)
        .frame(height: 11, alignment: .bottom)
    } else {
      HStack(spacing: 2) {
        line.0.font(.system(size: 6)).lineLimit(1)
        Spacer(minLength: 2)
        Text(verbatim: String(line.1.dropLast())).foregroundStyle(.secondary)
          + Text(verbatim: String(line.1.suffix(1)))
      }
      .font(.system(size: 6))
      .frame(height: 10)
    }
  }
}
