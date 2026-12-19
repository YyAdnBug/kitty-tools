// 设置 › 剪贴板、片段「高级…」里 ⓘ 弹出框的小舞台（2026-12-17「设置的演示」第 2 批，mac-whisker/settings.md「设置的演示」）：
// 面板大小（拖边改宽、拖下边多几行，启动器同一段）、识别图片中的文字（搜图里的字找到这张图）、片段的「在这些 App 里不展开片段」
// （左边普通 App 展开、右边名单里的 App 关键词原样留着）。剪贴板页外面那些行 2026-12-18 起在右边的演示窗格里（ClipboardPane.swift）。
// ClipboardSketch 是这几块的线框条目，和启动器「清空使用记录」ⓘ 用的时间轴条目。
// 一切是摆出来的：不读剪贴板、不读真的历史和名单、不写偏好。

import SwiftUI

/// 几块 ⓘ 共用的：线框条目、时间轴的条目
enum ClipboardSketch {
  /// 剪贴板里摆出来的几种条目（行首色块同面板里的种类色）
  enum Clip {
    static let text = SketchPanel.Row(tile: Style.Family.general, symbol: "text.alignleft")
    static let link = SketchPanel.Row(tile: Style.Family.url, symbol: "link", width: 0.45)
    static let image = SketchPanel.Row(tile: Style.Family.screenshot, symbol: "photo", width: 0.35)
  }

  /// 六条：第二条带星（收藏 / 片段不删），最旧的 drops 条普通的会被删
  static func entries(dropping drops: Int, starred: Set<Int> = [1]) -> [DemoTimeline.Entry] {
    var left = drops
    return (0..<6).map { index in
      let star = starred.contains(index)
      let expires = !star && left > 0
      if expires { left -= 1 }
      return DemoTimeline.Entry(id: index, starred: star, expires: expires)
    }
  }
}

// MARK: ⓘ 弹出框里的（「高级…」）

/// 面板大小：拖右边改宽、拖下边多露几行（剪贴板、启动器两处同一段）
struct PanelSizeDemo: View {
  enum Kind { case clipboard, launcher }
  let kind: Kind
  var staged: Int? = nil

  var body: some View {
    DemoStepper(last: 2, staged: staged) { step in
      let rows: [SketchPanel.Row] =
        kind == .clipboard
        ? [
          ClipboardSketch.Clip.text, ClipboardSketch.Clip.link,
          ClipboardSketch.Clip.image,
        ]
        : [LauncherRows.app, LauncherRows.command, LauncherRows.search]
      DemoCanvas(caption: "拖面板的边 → 改宽度和行数") {
        SketchPanel(rows: Array(rows.prefix(step >= 2 ? 3 : 2)), width: step >= 1 ? 190 : 140)
          .overlay(alignment: step >= 2 ? .bottom : .trailing) {
            Image(systemName: step >= 2 ? "arrow.up.and.down" : "arrow.left.and.right")
              .font(.system(size: 9, weight: .bold))
              .foregroundStyle(Style.brand)
              .padding(3)
              .background(Circle().fill(Color(nsColor: .controlBackgroundColor)))
              .offset(x: step >= 2 ? 0 : 8, y: step >= 2 ? 8 : 0)
              .opacity(step == 0 ? 0 : 1)
          }
          .scaleEffect(0.82)
      }
    }
  }
}

/// 识别图片中的文字：图片进历史时扫一遍，搜图里的字就找到这张图；关着时搜不到
struct ClipboardOCRDemo: View {
  let on: Bool
  var staged: Int? = nil

  var body: some View {
    DemoStepper(last: 2, staged: staged) { step in
      let caption: Text =
        on
        ? .demoCaption(String(localized: "搜图里的字"), result: String(localized: "找到这张图"))
        : .demoCaption(String(localized: "搜图里的字"), result: nil, unset: .off)
      VStack(spacing: 6) {
        HStack(spacing: 18) {
          // 一张带字的图，开着时一道扫描线扫过
          ZStack(alignment: .leading) {
            LinearGradient(
              colors: [Style.Family.screenshot.opacity(0.55), Style.Family.keyboard.opacity(0.45)],
              startPoint: .topLeading, endPoint: .bottomTrailing)
            VStack(alignment: .leading, spacing: 4) {
              Capsule().fill(.white.opacity(0.95)).frame(width: 40, height: 3)
              Capsule().fill(.white.opacity(0.8)).frame(width: 28, height: 3)
            }
            .padding(.leading, 8)
            if on {
              Rectangle().fill(Style.brand).frame(width: 2)
                .offset(x: step >= 1 ? 66 : 0)
                .opacity(step == 1 ? 1 : 0)
            }
          }
          .frame(width: 68, height: 46)
          .clipShape(RoundedRectangle(cornerRadius: 4, style: .continuous))
          SketchPanel(
            query: step >= 2 ? "1024" : nil,
            rows: step >= 2 && on ? [ClipboardSketch.Clip.image] : [], flash: step == 2,
            slots: 2, width: 140)
        }
        .frame(maxHeight: .infinity)
        caption.font(.caption).lineLimit(1).minimumScaleFactor(0.85)
      }
      .padding(.vertical, 8)
    }
  }
}

/// 片段的「在这些 App 里不展开片段」：左边普通 App 里打完关键词换成片段，右边名单里的 App 关键词原样留着
struct SnippetExcludedDemo: View {
  var staged: Int? = nil

  var body: some View {
    DemoStepper(last: 1, staged: staged) { step in
      DemoCanvas(caption: "名单里的 App → 关键词原样留着") {
        DemoCompareFrame {
          field(expanded: step >= 1, blocked: false)
        } right: {
          field(expanded: false, blocked: true)
        }
      }
    }
  }

  private func field(expanded: Bool, blocked: Bool) -> some View {
    HStack(spacing: 0) {
      if expanded {
        Capsule().fill(.black.opacity(0.5)).frame(width: 60, height: 3.5)
          .padding(2)
          .background(Style.brand.opacity(0.22), in: RoundedRectangle(cornerRadius: 2))
      } else {
        Text(verbatim: SnippetsPane.keyword)
          .font(.system(size: 10, design: .monospaced))
          .foregroundStyle(.black.opacity(0.85))
      }
      Rectangle().fill(Style.brand).frame(width: 1, height: 11).padding(.leading, 1)
    }
    .padding(8)
    .frame(width: 100, height: 40, alignment: .leading)
    .background(ThumbnailBlock(radius: 5))
    .overlay(alignment: .topTrailing) {
      if blocked {
        Image(systemName: "nosign")
          .font(.system(size: 13, weight: .semibold))
          .foregroundStyle(Color(nsColor: .systemOrange))
          .background(Circle().fill(Color(nsColor: .controlBackgroundColor)).padding(-1))
          .offset(x: 5, y: -5)
      }
    }
  }
}
