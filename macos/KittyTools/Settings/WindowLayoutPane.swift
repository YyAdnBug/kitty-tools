// 设置 › 窗口布局在右边演示窗格里的画面（2026-12-19 并进测试版时，原来页头那块演示 WindowLayoutDemo 改成窗格；骨架在
// SettingsDemoPane.swift，共用小件在 PaneParts.swift）。一小块桌面上一扇窗口，左下角是这一下按的键帽（照现在设的键，没设是一个
// 问号）和动作名。停在「快捷键」那一行上依次演居中、左半屏、右半屏、左上四分之一、左三分之一、最大化、还原：先淡淡描出要去的那块，
// 再把窗口弹过去；位置用插件自己的算法（WindowPlacement）在一块虚拟的屏上算。没停在行上时画左半屏摆好的样子。
// 一切是摆出来的：不发键、不动真的窗口、不写偏好。

import SwiftUI

struct WindowLayoutPane: View {
  let item: SettingsItem?
  /// 过程演到第几步（SettingsPaneCard 给）
  let step: Int
  @Environment(\.accessibilityReduceMotion) private var reduceMotion

  enum Spot: Hashable { case window, key }

  private static let size = SettingsPaneCard.picture
  /// 虚拟屏的可用区域（Cocoa 坐标，原点左下）
  static let screen = CGRect(x: 0, y: 0, width: 300, height: 165)
  /// 一开始那扇窗口
  static let home = CGRect(x: 30, y: 40, width: 140, height: 90)

  /// 一轮演哪几样、每样摆到哪（最后「还原」回到 home，下一轮接得上）
  static let tour: [(action: HotKeyAction, window: CGRect)] = {
    var window = home
    let actions: [HotKeyAction] = [
      .layoutCenter, .layoutLeftHalf, .layoutRightHalf, .layoutTopLeft, .layoutFirstThird,
      .layoutMaximize, .layoutRestore,
    ]
    return actions.map { action in
      window = WindowPlacement.frame(for: action, in: screen, window: window) ?? home
      return (action, window)
    }
  }()

  static func point(_ item: SettingsItem?) -> PanePoint {
    switch item {
    case .windowLayoutHotKeys?:
      // 第 0 步是原来的样子；之后每样两步：描出要去的那块、窗口弹过去
      PanePoint(
        spot: Spot.window, tag: "摆到哪",
        note: "按快捷键把前台窗口摆到半屏、四分之一、三分之一，或者最大化、居中、换屏；「还原窗口」回到原来的样子。",
        beats: [600] + tour.flatMap { _ in [320, 1100] })
    default:
      PanePoint(title: "窗口布局现在的样子", note: "停在左边任意一行上，这里就指给你看它管的是哪一块。")
    }
  }

  /// 这一步的样子：演的动作、窗口在哪、要去的那块（描着时）、键帽按着没有
  private var frame: (action: HotKeyAction, window: CGRect, zone: CGRect?, held: Bool) {
    guard item == .windowLayoutHotKeys else {
      let left = WindowPlacement.frame(for: .layoutLeftHalf, in: Self.screen, window: Self.home)
      return (.layoutLeftHalf, left ?? Self.home, nil, true)
    }
    guard step > 0 else { return (.layoutCenter, Self.home, nil, false) }
    let index = min((step - 1) / 2, Self.tour.count - 1)
    let entry = Self.tour[index]
    let before = index == 0 ? Self.home : Self.tour[index - 1].window
    return step % 2 == 1
      ? (entry.action, before, entry.window, true) : (entry.action, entry.window, nil, false)
  }

  var body: some View {
    let now = frame
    ZStack(alignment: .topLeading) {
      PaneDesk()
      desk(now).paneSpot(Spot.window)
      keys(now)
        .paneSpot(Spot.key)
        .offset(x: 10, y: Self.size.height - 22)
    }
    .frame(width: Self.size.width, height: Self.size.height, alignment: .topLeading)
    .clipped()
    .accessibilityHidden(true)
  }

  /// 菜单栏下面、键帽上面那块当可用区域，虚拟屏按它缩放
  private func desk(_ now: (action: HotKeyAction, window: CGRect, zone: CGRect?, held: Bool))
    -> some View
  {
    let top: CGFloat = PaneDesk<EmptyView>.menuBar + 6
    let width: CGFloat = Self.size.width - 16
    let height: CGFloat = Self.size.height - top - 30
    let area = CGRect(x: 8, y: top, width: width, height: height)
    let screen = Self.screen
    func place(_ rect: CGRect) -> CGRect {
      let x: CGFloat = area.minX + rect.minX / screen.width * area.width
      let y: CGFloat = area.minY + (screen.maxY - rect.maxY) / screen.height * area.height
      let w: CGFloat = rect.width / screen.width * area.width
      let h: CGFloat = rect.height / screen.height * area.height
      return CGRect(x: x, y: y, width: w, height: h)
    }
    let window = place(now.window)
    let zone = now.zone.map(place)
    return ZStack(alignment: .topLeading) {
      RoundedRectangle(cornerRadius: 4, style: .continuous)
        .fill(Style.brand.opacity(0.18))
        .overlay(
          RoundedRectangle(cornerRadius: 4, style: .continuous)
            .strokeBorder(Style.brand, style: StrokeStyle(lineWidth: 1.5, dash: [4, 3]))
        )
        .frame(width: zone?.width ?? window.width, height: zone?.height ?? window.height)
        .offset(x: zone?.minX ?? window.minX, y: zone?.minY ?? window.minY)
        .opacity(zone == nil ? 0 : 1)
        .animation(reduceMotion ? nil : Style.Curve.fadeIn, value: now.zone)
      ThumbnailBlock(radius: 4)
        .overlay(alignment: .topLeading) { titleBar }
        .frame(width: window.width, height: window.height)
        .offset(x: window.minX, y: window.minY)
        .animation(reduceMotion ? nil : Style.Motion.pop.curve, value: now.window)
    }
    .frame(width: Self.size.width, height: Self.size.height, alignment: .topLeading)
  }

  /// 窗口左上角的三个小圆点（看得出是一扇窗口）
  private var titleBar: some View {
    HStack(spacing: 2.5) {
      ForEach(0..<3, id: \.self) { _ in
        Circle().fill(Color.black.opacity(0.2)).frame(width: 4, height: 4)
      }
    }
    .padding(4)
  }

  /// 这一下按的键（照现在设的键；没设是一个问号）和动作名
  private func keys(_ now: (action: HotKeyAction, window: CGRect, zone: CGRect?, held: Bool))
    -> some View
  {
    let caps = KeyCombo.caps(now.action.hotKey?.display ?? "")
    return HStack(spacing: 3) {
      ForEach(Array((caps.isEmpty ? ["?"] : caps).enumerated()), id: \.offset) { _, cap in
        PaneKey(text: cap, primary: now.held && !caps.isEmpty, pressed: now.held)
      }
      Text(verbatim: now.action.title)
        .font(.system(size: 7.5, weight: .medium))
        .foregroundStyle(caps.isEmpty ? .tertiary : .secondary)
        .padding(.leading, 3)
    }
  }
}
