// 截图待选时按住 ⌘ 点几扇窗口、松开 ⌘ 一起截（2026-12-30）：几扇窗口的外框合成一块选区，之后标注、出图照旧；
// 窗口和窗口之间的空隙在屏上压暗，出图是透明的（WindowShot 按冻结时的前后次序拼）。只在同一块屏里选。

import AppKit

extension SelectionView {
  /// 现在能不能按住 ⌘ 点选几扇：截图模式待选时；⌥S、长截图框完就自动往下走，不给选
  private var picksGroup: Bool {
    mode == .capture && annotates && !isAdjusting && !session.autoTranslates && !session.autoScrolls
      && !session.hasSelection(besides: self)
  }

  /// 按着 ⌘ 待选：指针下整扇窗口的下标（不认窗口里的元素）
  func groupCandidate(at point: CGPoint) -> Int? {
    guard modifiers.contains(.command), picksGroup else { return nil }
    return windows.firstIndex { $0.contains(point) }
  }

  /// ⌘ 单击：点到窗口就选上 / 去掉它。返回 true = 这一下归它（点在桌面上也归它：不当成截整屏）
  func toggleGroup(at point: CGPoint) -> Bool {
    guard modifiers.contains(.command), picksGroup else { return false }
    guard let index = groupCandidate(at: point) else {
      if windowGroup.isEmpty { return false }
      NSSound.beep()
      return true
    }
    if let place = windowGroup.firstIndex(of: index) {
      windowGroup.remove(at: place)
    } else {
      windowGroup.append(index)
    }
    if !windowGroup.isEmpty {
      flashHint([
        String(localized: "已选 \(windowGroup.count) 扇窗口"), String(localized: "松开 ⌘ 一起截"),
      ])
    }
    return true
  }

  /// 松开 ⌘：选了几扇就合成一块选区；只选了一扇同平常单击它
  func finishGroup() {
    guard !windowGroup.isEmpty else { return }
    let picked = windowGroup.sorted()
    windowGroup = []
    guard picksGroup else { return }
    let frames = picked.map { windows[$0].intersection(bounds) }
    let union = frames.dropFirst().reduce(frames[0]) { $0.union($1) }
    if picked.count == 1 {
      if windows[picked[0]] == union, let id = windowID(picked[0]) {
        clickedWindow = (id, union, picked[0])
      }
    } else {
      groupedWindows = (union, picked)
      Log.screenshot.info("一起截几扇窗口：\(picked.count) 扇")
    }
    select(union)
  }

  func windowID(_ index: Int) -> CGWindowID? {
    windowIDs.indices.contains(index) ? windowIDs[index] : nil
  }

  /// 选区还是合出来的那一块、没贴译文（同 windowShot 对单扇窗口的条件）：里面的窗口
  var shownGroup: [Int]? {
    guard let groupedWindows, groupedWindows.frame == selection, untranslated == nil else {
      return nil
    }
    return groupedWindows.indices
  }

  /// 不压暗的那几块：点选着的窗口（连同指针下的那扇），或合好的那块选区里的窗口；没在用时 nil
  func groupHoles(hovered: CGRect?) -> CGPath? {
    let indices = shownGroup ?? (selection == nil ? windowGroup : [])
    guard !indices.isEmpty else { return nil }
    let frames =
      indices.map { windows[$0].intersection(bounds) }
      + (selection == nil ? [hovered].compactMap(\.self) : [])
    let paths = frames.map { Self.roundedPath($0, radius: cornerRadius(of: $0)) }
    return paths.dropFirst().reduce(paths[0]) { $0.union($1) }
  }

  /// 出图时每扇窗口各截一张（从后到前），连同没选的窗口挡住它的那几块一起交出去
  func groupShot() -> WindowShot.Pending? {
    guard let indices = shownGroup, let selection else { return nil }
    let snapshot = session.snapshotWindow
    return WindowShot.Pending(
      shot: Task { nil },
      group: indices.sorted(by: >).map { index in
        let frame = windows[index].intersection(bounds)
        return WindowShot.Part(
          shot: Task { [id = windowID(index)] in
            guard let id else { return nil }
            return await snapshot(id)
          },
          frame: frame.offsetBy(dx: -selection.minX, dy: -selection.minY),
          covered: WindowShot.covered(index, windows: windows, owners: owners))
      },
      shadowed: styleDefaults.bool(forKey: Prefs.screenshotWindowShadow))
  }
}
