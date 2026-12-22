// 快速记一条存好后，一张纸条从面板的正文处飞进屏幕边那叠的药丸（2026-12-09 手感 F3，拍板页「手感」；长相在
// mac-whisker/notes.md「快速记一条」）。和截图飞入（S1，Screenshot/FlyCard.swift）同一套弹簧：x spring(0.42, 0.10)、
// y spring(0.50, 0.10)（两轴时长不同走出一道弧线），尺寸 spring(0.45, 0) 一路缩成药丸里一道色条那么大，字在缩的头
// 0.2 s 里淡掉；不出声、没有角标。落进去的那一下由调用方给（NoteDeckPill.arrive：那一道弹出来、药丸鼓一下）。
// 窗口只取起终点的并集、不接鼠标，落进去就关；挂过 NSHostingView 的窗口 close 后 AppKit 不释放，放回复用池（同 FlyCard）。
// 减弱动态效果时调用方不飞，照旧出岛。

import AppKit
import SwiftUI

enum NoteFly {
  private static var idle: [NSPanel] = []
  /// 起飞到落进去：y 那根弹簧（0.50 s、bounce 0.10）到 0.65 s 才停稳，早关的话纸条会在离那道色条几点的地方没了
  private static let duration = 0.65

  /// title / excerpt：纸条上的两行；color：纸色（Note.color）；start、end：屏幕坐标（正文那一块、药丸里那一道）
  static func fly(
    title: String, excerpt: String, color: Int, from start: CGRect, to end: CGRect,
    land: @escaping () -> Void
  ) {
    let union = start.union(end).insetBy(dx: -40, dy: -40)
    let local = { (rect: CGRect) in
      CGRect(
        x: rect.minX - union.minX, y: union.maxY - rect.maxY, width: rect.width,
        height: rect.height)
    }
    let panel = idle.popLast() ?? makePanel()
    panel.setFrame(union, display: false)
    let host = NSHostingView(
      rootView: NoteFlyView(
        title: title, excerpt: excerpt, paper: NotePaper.of(color: color), start: local(start),
        end: local(end)))
    host.sizingOptions = []
    panel.setHostedContent(host)
    panel.orderFrontRegardless()
    Task {
      try? await Task.sleep(for: .seconds(duration))
      land()
      panel.close()
      // 下一轮再拆视图：别在它自己的 SwiftUI 任务里把它释放
      try? await Task.sleep(for: .milliseconds(50))
      panel.contentView = nil
      idle.append(panel)
    }
  }

  private static func makePanel() -> NSPanel {
    let panel = NSPanel(
      contentRect: .zero, styleMask: [.borderless, .nonactivatingPanel], backing: .buffered,
      defer: true)
    panel.hidesOnDeactivate = false
    panel.isOpaque = false
    panel.backgroundColor = .clear
    panel.hasShadow = false
    panel.ignoresMouseEvents = true
    panel.level = .statusBar
    panel.collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary, .ignoresCycle]
    panel.animationBehavior = .none
    panel.isReleasedWhenClosed = false
    return panel
  }
}

/// 纸条：纸色的底、顶上一道色条、标题和一行摘要（墨色），飞的时候缩成一道色条
private struct NoteFlyView: View {
  let title: String
  let excerpt: String
  let paper: NotePaper
  /// 起点（正文那一块）、终点（药丸里那一道），窗口内坐标（原点左上）
  let start: CGRect
  let end: CGRect

  @State private var flying = false

  // 弹簧同 FlyCard（S1 的参数，mac-whisker §5）；字、顶上那道色条和阴影在头 0.2 s 里淡掉，纸色在 0.4 s 里变成色条的颜色，
  // 圆角从卡片的 10 收到色条的半高
  var body: some View {
    let rect = flying ? end : start
    let shape = RoundedRectangle(
      cornerRadius: flying ? min(end.width, end.height) / 2 : Style.Radius.card, style: .continuous)
    VStack(alignment: .leading, spacing: 4) {
      Text(verbatim: title).font(.system(size: Style.FontSize.title, weight: .semibold))
        .foregroundStyle(paper.ink)
      Text(verbatim: excerpt).font(.system(size: Style.FontSize.body)).foregroundStyle(
        paper.secondaryInk)
    }
    .lineLimit(1)
    .padding(.horizontal, NoteCaptureModel.Layout.margin)
    .padding(.top, 16)
    // 字按起点的宽排好，跟着纸缩、被裁掉
    .frame(width: start.width, alignment: .leading)
    .animation(Style.Curve.noteFlyFade) { $0.opacity(flying ? 0 : 1) }
    .animation(Style.Curve.flyFrame) {
      $0.frame(width: rect.width, height: rect.height, alignment: .topLeading)
    }
    .animation(Style.Curve.noteFlyFade) {
      $0.overlay(alignment: .top) { paper.strip.frame(height: 4).opacity(flying ? 0 : 1) }
    }
    .animation(Style.Curve.noteFlyPaper) {
      $0.background(flying ? paper.strip : paper.paper, in: shape).clipShape(shape)
    }
    .animation(Style.Curve.noteFlyFade) {
      $0.shadow(color: .black.opacity(flying ? 0 : 0.22), radius: 14, y: 5)
    }
    .animation(Style.Curve.flyRise) { $0.offset(y: rect.midY) }
    .animation(Style.Curve.flySlide) { $0.offset(x: rect.midX) }
    .position(x: 0, y: 0)
    .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .topLeading)
    .accessibilityHidden(true)
    // 第一帧是纸条摆在正文处，下一帧起飞
    .task { flying = true }
  }
}
