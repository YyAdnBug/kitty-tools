// 刘海岛双指往上推（2026-12-09 手感第二轮 G2，拍板页「手感第二轮」，小样 https://claude.ai/artifact/DaW2ABwouMw9T2masGDEKU）：
// 岛跟着手指往刘海里缩（推到一半前 1:1、之后减半，越往上越沉），内容跟着淡、糊、缩；松手推过一半、或者推得够快
// （600 点/秒）就接着缩进去——走原来的 swipeAway（挂着的提醒算「知道了」）——不够就带一点弹地弹回来（pop）。
// 推过「松手就收」的那一下、退回来时各给一下触感（岛自己的触感开关）。只在刘海屏、岛开着时跟；没刘海的屏、减弱动态
// 效果时照旧推够 24 点当场收（IslandHost）。数字是小样里定的

import AppKit
import SwiftUI

extension Island {
  /// 推到几成开始变沉、变沉以后跟多少
  nonisolated static let pullEase: CGFloat = 0.5
  nonisolated static let pullDrag: CGFloat = 0.5
  /// 推过几成、推多快（点/秒，且至少推过 8%）松手就收
  nonisolated static let pullCommit: CGFloat = 0.5
  nonisolated static let pullSpeed: CGFloat = 600

  /// 手指往上走了 distance、这一次能缩的全程是 travel 时，岛缩回去几成（纯函数，0…1）
  nonisolated static func pulled(_ distance: CGFloat, travel: CGFloat) -> CGFloat {
    let travel = max(travel, 1)
    let ease = travel * pullEase
    let moved =
      distance <= ease ? max(distance, 0) : ease + (distance - ease) * pullDrag
    return min(moved / travel, 1)
  }

  /// 这一次手势从哪一下起算「往上推」、开始跟（纯函数）：往上走了 6 点以上、而且明显比横着多（1.5 倍；横着滑切歌的
  /// 不会被它截走）。比原来「推够 24 点才收」早，岛从手指一动就跟
  nonisolated static func startsPull(slide: CGFloat, swipe: CGFloat) -> Bool {
    swipe >= 6 && swipe > abs(slide) * 1.5
  }

  /// 松手收不收（纯函数）：推过一半，或者推得够快（轻轻一碰不算）
  nonisolated static func pullCommits(_ pull: CGFloat, speed: CGFloat) -> Bool {
    pull >= pullCommit || (speed >= pullSpeed && pull > 0.08)
  }

  /// 松手时的手速（点/秒，纯函数）：最近 80 ms 里手指走了多远 ÷ 用了多久；停住再松手是 0
  nonisolated static func pullSpeed(
    of samples: [(time: CFTimeInterval, distance: CGFloat)], at now: CFTimeInterval
  ) -> CGFloat {
    let recent = samples.filter { now - $0.time <= 0.08 }
    guard let first = recent.first, let last = recent.last, last.time > first.time else { return 0 }
    return (last.distance - first.distance) / max(CGFloat(last.time - first.time), 0.008)
  }

  /// 开始跟手：刘海屏、岛开着、没减弱动态效果才跟；false = 照旧推够就收
  func beginPull() -> Bool {
    guard isOpen, case .notch(let width, let height) = geometry, !Style.reduceMotion else {
      return false
    }
    pullSettle?.cancel()
    isPullSettling = false
    pullTravel = max(
      shapeFrame.height - IslandGeometry.tucked(notchWidth: width, notchHeight: height).height, 1)
    pullArmed = false
    isPulling = true
    return true
  }

  /// 手指往上一共走了 distance：当场跟（不带动画）；推过 / 退回「松手就收」那一下给触感
  func pull(to distance: CGFloat) {
    guard isPulling else { return }
    let next = Self.pulled(distance, travel: pullTravel)
    var instant = Transaction()
    instant.disablesAnimations = true
    withTransaction(instant) { pull = next }
    let armed = next >= Self.pullCommit
    if armed != pullArmed {
      pullArmed = armed
      haptic()
    }
  }

  /// 松手：推够了接着缩进去（同双指上滑收起：挂着的提醒算「知道了」）；不够带一点弹地弹回来
  func releasePull(speed: CGFloat) {
    guard isPulling else { return }
    isPulling = false
    // 推着的时候岛已经被收了（到点、别处收的）：没有要收的，回到 0 就是
    guard isOpen else { return resetPull() }
    if Self.pullCommits(pull, speed: speed) {
      // 推了几成留着：形体从现在的样子接着缩（收起的目标不看它），内容带着现在的淡、糊退场；下次打开前清（resetPull）
      swipeAway()
      // 没真收（排着一条、挂着一条：dismiss 换上了它）：从推到的样子长回新的那一条。真收的时候 content 已经空了
      // （isOpen 要晚两帧才变，不能拿它认）
      if content != nil || isBoardOpen { withAnimation(Self.resize) { pull = 0 } }
      return
    }
    isPullSettling = true
    withAnimation(Style.Motion.pop.animation()) { pull = 0 }
    pullSettle = Task { [weak self] in
      try? await Task.sleep(for: .seconds(0.5))
      guard !Task.isCancelled else { return }
      self?.isPullSettling = false
    }
  }

  /// 不跟了、当场回到 0（新的一条出来、推着的时候被收了）
  func resetPull() {
    pullSettle?.cancel()
    isPulling = false
    isPullSettling = false
    pullArmed = false
    guard pull != 0 else { return }
    var instant = Transaction()
    instant.disablesAnimations = true
    withTransaction(instant) { pull = 0 }
  }
}
