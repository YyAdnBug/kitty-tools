// 设置 › 状态屏（插件）在右边演示窗格里的画面（2026-12-18 推到全部页；骨架在 SettingsDemoPane.swift，共用小件在 PaneParts.swift）。
// 一小块写实的桌面被真的状态屏画面盖住（StatusScreenView，同设置里改状态时那块预览：表情是动画表情的静止那一帧、标题、说明、
// 几点开始；透出的样式底下垫着桌面，不遮屏的只在菜单栏下面一颗胶囊）。按行（同一种场景里扫过只是那一圈挪）：
// - 状态：盖住屏幕的是排在最前面的那个；停在列表里的哪一个上换成它
// - 按快捷键直接进入：停在行上循环演按下快捷键 → 开着直接进第一个，关着先出一排卡片（缩小的同一个画面 + 数字键）
// - 告示上的动画：表情会动、屏幕边上探出一双眼睛（关掉就没有）
// - 自动下载动画表情：选图标那一格里第一次用到的表情——开着一圈进度走满、换成清楚的那张；关着一直是缩略图
// - 怎么退出：停在行上循环演按住 Esc，底部提示的圈走起来；退出提示：有人动了鼠标，底部冒出提示（关掉就不冒）
// 一切是摆出来的：不进入状态屏、不拦输入、不下载表情、不写偏好；状态列表照偏好里那份读（同菜单栏、启动器）。

import SwiftUI

struct StatusScreenPane: View {
  let item: SettingsItem?
  /// 状态列表里停在哪一个（StatusPreset.id）；nil = 排在最前面的
  let detail: String?
  let step: Int
  @AppStorage(Prefs.statusScreenPresets) private var data: Data?
  @AppStorage(Prefs.statusScreenHotKeyEntersFirst) private var entersFirst = false
  @AppStorage(Prefs.statusScreenAnimations) private var animations = true
  @AppStorage(Prefs.statusScreenExitHint) private var exitHint = true
  @AppStorage(Prefs.emojiPackDownloads) private var downloads = true
  @AppStorage(HotKeyAction.statusScreen.prefsKey) private var hotKeyData: Data?
  @Environment(\.accessibilityReduceMotion) private var reduceMotion

  enum Spot: Hashable { case notice, picker, key, emoji, hint }

  private static let size = SettingsPaneCard.picture
  /// 状态屏的画面按多宽的屏排（同设置里改状态时那块预览）
  private static let screenWidth: CGFloat = 1200

  static func point(_ item: SettingsItem?, detail: String?) -> PanePoint {
    switch item {
    case .statusList?:
      if detail != nil {
        return PanePoint(spot: Spot.notice, tag: "这个状态", note: "单击这一行改它的标题、样式、电源和自动结束；拖动调整先后。")
      }
      return PanePoint(
        spot: Spot.notice, tag: "告示", note: "进入一个状态，照它的样式盖住屏幕；全局快捷键进的是排在最前面的那个。")
    case .statusEntersFirst?:
      return PanePoint(
        spot: Spot.picker, tag: "按快捷键之后", note: "开着直接进排在最前面的状态；关着先出一排卡片，按数字键选一个。",
        beats: [1000, 2400])
    case .statusAnimations?:
      return PanePoint(spot: Spot.notice, tag: "表情和眼睛", note: "表情会动、屏幕边上探出一双眼睛；关掉后表情停着、不做出场。")
    case .statusEmojiDownloads?:
      return PanePoint(
        spot: Spot.emoji, tag: "动画表情", note: "第一次用到的表情联网下好才会动；关着先显示缩略图。",
        beats: [800, 1200, 2000])
    case .statusExit?:
      return PanePoint(
        spot: Spot.hint, tag: "按住 Esc", note: "按住 Esc 两秒退出；或者动一下鼠标，再按住底部的提示两秒。",
        beats: [800, 2200])
    case .statusExitHint?:
      return PanePoint(spot: Spot.hint, tag: "退出提示", note: "有人碰键盘鼠标时底部提示怎么退出；关掉后只能按住 Esc 两秒。")
    default:
      return PanePoint(title: "状态屏现在的样子", note: "停在左边任意一行上，这里就指给你看它管的是哪一块。")
    }
  }

  // MARK: 读设置

  private var presets: [StatusPreset] { StatusPreset.decode(data) }

  /// 盖住屏幕的是哪一个：列表里停着的那个，不然排在最前面的；没停在行上（这一页、插件页和介绍页画的「现在的样子」）和
  /// 动画、退出那几行要看得见告示，挑第一个告示 / 透出的（自带的第一个「清洁屏幕」是整屏熄黑，画出来只是一块黑）
  private var preset: StatusPreset {
    let list = presets
    if let detail, let pointed = list.first(where: { $0.id == detail }) { return pointed }
    switch item {
    case nil, .statusAnimations?, .statusExit?, .statusExitHint?, .statusEmojiDownloads?:
      return list.first { $0.style == .sign || $0.style == .dim }
        ?? StatusPreset.builtIn.first { $0.id == "back" } ?? StatusPreset.builtIn[0]
    default: return list.first ?? StatusPreset.builtIn[0]
    }
  }

  /// 状态屏的全局快捷键（键帽上的字）；没设时画一个键盘
  private var hotKey: String? {
    HotKey.stored(hotKeyData, fallback: HotKeyAction.statusScreen.defaultHotKey)?.display
  }

  // MARK: 画面

  var body: some View {
    ZStack(alignment: .topLeading) {
      desk
      switch item {
      case .statusEntersFirst?: entering
      case .statusEmojiDownloads?:
        screen(preset)
        emojiGrid
      case .statusExit?:
        screen(preset, hint: true, held: step >= 1 ? 0.8 : 0)
      case .statusExitHint?:
        screen(preset, hint: exitHint)
        if !exitHint {
          PaneGhost(radius: 6).frame(width: 52, height: 12).paneSpot(Spot.hint)
            .frame(width: Self.size.width).offset(y: Self.size.height - 26)
        }
        StageCursor().offset(x: 150, y: 120)
      case .statusAnimations?:
        screen(preset, peek: animations)
      default:
        screen(preset)
      }
    }
    .frame(width: Self.size.width, height: Self.size.height, alignment: .topLeading)
    .clipped()
    .animation(
      reduceMotion ? nil : Style.Motion.settle.curve,
      value: ["\(entersFirst)", "\(animations)", "\(exitHint)", "\(downloads)", detail ?? "-"]
    )
    .accessibilityHidden(true)
  }

  /// 被盖住的桌面：一扇文稿（透出、不遮屏的样式看得见它）
  private var desk: some View {
    ZStack(alignment: .topLeading) {
      PaneDesk()
      PaneWindow(title: Text("产品周会纪要"), size: CGSize(width: 180, height: 120)) {
        VStack(alignment: .leading, spacing: 4) {
          Text("产品周会纪要").font(.system(size: 9, weight: .bold))
          Text("1. 首页改版下周三上线").font(.system(size: 6.5))
          Text("2. 搜索框挪到顶上").font(.system(size: 6.5))
        }
        .foregroundStyle(Color(nsColor: .textColor))
        .padding(8)
      }
      .offset(x: 30, y: 30)
    }
  }

  /// 真的状态屏画面（StatusScreenView）按一块 1200 宽的屏排好再缩到画面大小；hint：底部的退出提示，held：按住了多少；
  /// peek：眼睛从右边探出来
  private func screen(
    _ preset: StatusPreset, hint: Bool = false, held: Double = 0, peek: Bool = false
  )
    -> some View
  {
    let scale = Self.size.width / Self.screenWidth
    let startedAt = Calendar.current.date(bySettingHour: 14, minute: 2, second: 0, of: .now) ?? .now
    let screen = StatusScreen(
      showing: preset, startedAt: startedAt, elapsed: 83, showsHint: hint, held: held,
      peek: peek ? StatusScreen.Peek(edge: .right, along: 0.35) : nil)
    return StatusScreenView(screen: screen)
      .id("\(preset.id)|\(hint)|\(held)|\(peek)")
      .frame(width: Self.screenWidth, height: Self.size.height / scale)
      .scaleEffect(scale, anchor: .topLeading)
      .frame(width: Self.size.width, height: Self.size.height, alignment: .topLeading)
      // 不遮屏的胶囊摆在菜单栏下面
      .offset(y: preset.style == .clear ? PaneDesk<EmptyView>.menuBar - 4 : 0)
      .overlay(alignment: .bottom) {
        if hint {
          Color.clear.frame(width: 60, height: 14).paneSpot(Spot.hint).padding(.bottom, 8)
        }
      }
      .paneSpot(Spot.notice, also: [Spot.hint, Spot.emoji, Spot.picker])
      .transition(.opacity.combined(with: .scale(scale: 0.96)))
  }

  /// 按快捷键直接进入：第 0 步左下角按下快捷键；第 1 步开着直接盖住屏幕，关着先出一排卡片（前三个，第一张选中）
  @ViewBuilder private var entering: some View {
    if step >= 1, entersFirst {
      screen(presets.first ?? StatusPreset.builtIn[0]).paneSpot(Spot.picker)
    } else if step >= 1 {
      picker.transition(.opacity)
    }
    keyCap
  }

  private var keyCap: some View {
    Group {
      if let hotKey {
        PaneKey(text: hotKey, primary: step == 0, pressed: step == 0).scaleEffect(1.4)
      } else {
        Image(systemName: "keyboard").font(.system(size: 12))
          .foregroundStyle(.white)
          .padding(3)
          .background(Color(nsColor: Style.HUD.fill), in: RoundedRectangle(cornerRadius: 4))
      }
    }
    .paneSpot(Spot.key, also: [Spot.picker])
    .offset(x: 14, y: Self.size.height - 24)
  }

  /// 选状态的面板：屏幕压暗，正中一排缩小的状态（真的画面），下面数字键和标题；第一张描强调色
  private var picker: some View {
    ZStack {
      Color.black.opacity(0.45)
      HStack(alignment: .top, spacing: 8) {
        ForEach(Array(presets.prefix(3).enumerated()), id: \.offset) { index, preset in
          VStack(spacing: 3) {
            StatusPreview(preset: preset)
              .frame(width: 64, height: 40)
              .padding(1.5)
              .overlay {
                if index == 0 {
                  RoundedRectangle(cornerRadius: 6, style: .continuous)
                    .strokeBorder(Style.brand, lineWidth: 1.5)
                }
              }
            HStack(spacing: 2) {
              PaneKey(text: "\(index + 1)")
              Text(preset.displayTitle).font(.system(size: 5.5)).foregroundStyle(.white)
                .lineLimit(1)
            }
            .frame(width: 66)
          }
        }
      }
      .padding(8)
      .background(.ultraThinMaterial, in: RoundedRectangle(cornerRadius: 9, style: .continuous))
      .environment(\.colorScheme, .dark)
      .paneSpot(Spot.picker)
    }
    .frame(width: Self.size.width, height: Self.size.height)
  }

  /// 自动下载动画表情：选图标的那一格（三个第一次用到的表情），中间那个开着时一圈进度走满、换成清楚的；关着一直是缩略图
  private var emojiGrid: some View {
    EmojiDownloadSketch.Screen(
      on: downloads, progress: step >= 1 ? 1 : 0, wiggle: step >= 2 && downloads ? 1 : 0
    )
    .padding(8)
    .background(.regularMaterial, in: RoundedRectangle(cornerRadius: 10, style: .continuous))
    .overlay(RoundedRectangle(cornerRadius: 10, style: .continuous).hairlineBorder())
    .shadow(color: .black.opacity(0.3), radius: 6, y: 3)
    .scaleEffect(0.8)
    .paneSpot(Spot.emoji)
    .frame(width: Self.size.width, height: Self.size.height)
  }
}
