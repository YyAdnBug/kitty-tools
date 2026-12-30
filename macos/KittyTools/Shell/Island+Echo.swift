// 刘海岛在每块屏上都显示（2026-12-30，设置 › 刘海岛「显示在」选「所有显示器」）：能鼓起、能展开的岛还是只有一座，指针到哪块屏它就
// 挪到哪块屏（followHome）；别的屏上各一份副本，只画收着的样子（刘海两边的活动、「空闲时也显示」的那块黑），不接鼠标、不出提示。
// 副本就是一个「摆出来的岛」（isStaged）加一扇自己的窗口：画面和真的岛是同一份 IslandView，挪过来、挪走时对得上。
// 真的岛盖着的那块屏上副本透明，但内容一直跟着更新——换屏时先把留下的那份亮出来、再挪走真的，中间不空一拍。
// 别家每块屏一座完整的岛，踩过的：提示、按钮残在另一块屏上（Atoll #877）、拔掉显示器后窗口还留着（boring.notch #363）、
// 一块屏的坐标用在另一块上把内容挤没了（Atoll #931）。

import AppKit
import SwiftUI

extension Island {
  /// 副本照着现在的活动、屏幕、设置对一遍（谁变了谁调，可以多调）。家只有一块、不是「所有显示器」时一份都不留
  func syncEchoes() {
    guard !isStaged else { return }
    let homes = hasExtras && display == .all && self.homes.count > 1 ? self.homes : []
    // 拔掉的、换了分辨率 / 位置的那几份扔掉
    for echo in echoes where !homes.contains(where: { echo.home?.matches($0) == true }) {
      echo.dwell?.cancel()
      echo.window?.close()
      echo.window = nil
    }
    echoes.removeAll { $0.window == nil }
    for home in homes where !echoes.contains(where: { $0.home?.matches(home) == true }) {
      echoes.append(Self.makeEcho(home, hidesFromCapture: hidesFromCapture))
    }
    for echo in echoes {
      // 接拔屏幕时系统会自己挪窗口：不在该在的位置就摆回去
      if let window = echo.window, let home = homes.first(where: { echo.home?.matches($0) == true })
      {
        let frame = Self.frame(
          home.geometry, on: home.screen.frame, visible: home.screen.visibleFrame)
        if window.frame != frame { window.setFrame(frame, display: false) }
      }
      echo.activities = activities
      echo.focusMark = focusMark
      echo.outlined = outlined
      echo.refreshWings()
      let idle = keepsIdleNotch && echo.drawnNotch
      if echo.isShowingIdleNotch != idle {
        withAnimation(idle ? Self.grow : Style.Motion.retract.animation()) {
          echo.isShowingIdleNotch = idle
        }
      }
      reveal(echo)
    }
  }

  /// 一份副本这会儿看不看得见：真的岛就在那块屏上、那块屏全屏要藏着、没东西可画时透明。
  /// ponytail: 透明着也不排下去（排下去再排上来，窗口会掉出所有桌面，issue #55），一块屏常驻一扇窗口；嫌占内存再改成用完就关
  private func reveal(_ echo: Island) {
    guard let window = echo.window, let frame = echo.home?.screen.frame else { return }
    let covered = placedAtHome && home?.screen.frame == frame
    let hidden = hidesInFullScreen && fullScreens.contains(frame)
    let empty = !echo.isShowingWings && !echo.isShowingIdleNotch
    echo.dwell?.cancel()
    guard covered || hidden || empty else {
      window.alphaValue = 1
      AudioLevels.shared.sync()
      return
    }
    guard window.alphaValue > 0 else { return }
    // 等一等再透明：真的岛刚挪过来还没画上（两份叠着看不出来）；没东西了是等它缩回去
    echo.dwell = Task { [weak window] in
      try? await Task.sleep(for: empty ? Self.retractTime : .milliseconds(60))
      guard !Task.isCancelled else { return }
      window?.alphaValue = 0
      AudioLevels.shared.sync()
    }
  }

  private static func makeEcho(_ home: Home, hidesFromCapture: Bool) -> Island {
    let echo = Island(showing: nil, geometry: home.geometry, drawnNotch: home.drawn)
    echo.homes = [home]
    echo.hidesFromCapture = hidesFromCapture
    let window = echo.makeWindow()
    echo.window = window
    // 读屏只念真的那一座
    window.setAccessibilityHidden(true)
    window.alphaValue = 0
    echo.place(window, on: home.screen)
    // 先按收着的样子排一遍再长耳朵（同 showWindow：不然没有动画的起点）
    window.contentView?.layoutSubtreeIfNeeded()
    window.orderFrontRegardless()
    return echo
  }

  /// 指针换了屏：真的岛跟过去（那块屏上有它的位置才去）。正开着提示、卡片、那一张、鼓起着、还在缩的时候不挪，等它收了、指针再动
  /// 一下；刘海下面垂着的那一句（歌词、歌名）跟着走
  func followHome() {
    guard homes.count > 1, !isStaged, !holdsKeyboard,
      isGlance || (!isOpen && !isPeeking && !isRetracting && !pinched && stretch == 0),
      let next = homes.first(where: {
        NSMouseInRect(NSEvent.mouseLocation, $0.screen.frame, false)
      }), next.screen.frame != home?.screen.frame
    else { return }
    guard let window else {
      home = next
      return syncEchoes()
    }
    Self.withoutAnimation { place(window, on: next.screen) }
    if isShowingWings || isShowingIdleNotch || isGlance {
      showWindow(on: next.screen)
    } else {
      window.orderOut(nil)
    }
  }

  /// 换了桌面：副本的窗口还在不在当前桌面上（issue #55，同 verifyOnScreen），不在就扔掉重做
  func verifyEchoes() {
    guard !echoes.isEmpty else { return }
    echoCheck?.cancel()
    echoCheck = Task { [weak self] in
      for echo in self?.echoes ?? [] {
        guard let window = echo.window, await Self.stillLost(window) else { continue }
        guard !Task.isCancelled, let self, self.echoes.contains(where: { $0 === echo }) else {
          return
        }
        let now = ContinuousClock.now
        if let echoesRebuiltAt, now - echoesRebuiltAt < Self.rebuildGap { return }
        self.echoesRebuiltAt = now
        Log.island.warning("刘海岛的副本不在当前桌面上，换新的")
        for echo in self.echoes {
          echo.window?.close()
          echo.window = nil  // 窗口和岛互相拿着，不断开就都放不掉
        }
        self.echoes = []
        return self.syncEchoes()
      }
    }
  }

  /// 那几块屏里现在归哪一块（纯函数）：岛正开着就不动；否则指针在的那块、原来的那块、第一块（主显示器）
  static func pickHome(
    _ screens: [CGRect], current: CGRect?, pointer: CGPoint, stays: Bool
  ) -> Int? {
    let kept = current.flatMap { screens.firstIndex(of: $0) }
    if stays, let kept { return kept }
    return screens.firstIndex { NSMouseInRect(pointer, $0, false) } ?? kept
      ?? screens.indices.first
  }
}
