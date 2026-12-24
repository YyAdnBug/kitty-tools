// 刘海岛双指往上推（2026-12-09 手感第二轮 G2，拍板页「手感第二轮」，小样 https://claude.ai/artifact/DaW2ABwouMw9T2masGDEKU）：
// 岛跟着手指往刘海里缩（推到一半前 1:1、之后减半，越往上越沉），内容跟着淡、糊、缩；松手推过一半、或者推得够快
// （600 点/秒）就接着缩进去——走原来的 swipeAway（挂着的提醒算「知道了」）——不够就带一点弹地弹回来（pop）。
// 推过「松手就收」的那一下、退回来时各给一下触感（岛自己的触感开关）。只在刘海屏、岛开着时跟；没刘海的屏、减弱动态
// 效果时照旧推够 24 点当场收（IslandHost）。数字是小样里定的。
// 往下推着开（2026-12-10，用户：「往下推和点击展开的动画效果不对了，期望保持和向上推一致」）是同一套反着走：刘海上没开着
// 东西时往下推，那一张 / 最要紧那个活动的卡片当场开出来、pull 从 1（还是开之前的鼓起 / 耳朵，pullRest）跟着手指往 0 走，
// 形体从开之前的样子长开、内容跟着亮起来；松手推过一半或推得够快就落到开着的样子（settleOpen），不够就收回去（同往上推
// 够了：从推到的样子接着缩）。点刘海、往下滑够 24 点开（openTop）也走 settleOpen——没有手指，就是推够了松手的那一下；
// 不再先缩一下再弹（Alcove 那一缩只留给停在上面自动展开）。打开走 island、往上推没推够弹回来走 pop（2026-12-24 用户在
// 四版里挑了最早那版的节奏：原来打开也走 pop，长到九成 143 ms，比最早的 195 ms 急）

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

  /// 这一次手势从哪一下起算「往上推」、开始跟（纯函数；往下推着开时传 −swipe）：往上走了 6 点以上、而且明显比横着多
  /// （1.5 倍；横着滑切歌的不会被它截走）。比原来「推够 24 点才收」早，岛从手指一动就跟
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
    settling = nil
    pullRest = nil
    pullTravel = max(
      shapeFrame.height - IslandGeometry.tucked(notchWidth: width, notchHeight: height).height, 1)
    pullArmed = false
    isPulling = true
    return true
  }

  /// 往下推着开（同 swipeDown 打开的那一路：刘海屏、上面没开着东西）：当场开出来，但形体还是开之前的样子、内容看不见
  /// （pull 1），之后跟手。false = 照旧推够 24 点开 / 轮到下一个（swipeDown）
  func beginOpen() -> Bool {
    guard case .notch = geometry, !Style.reduceMotion, respondsToNotch, !isSuppressed(),
      content == nil, !isBoardOpen
    else { return false }
    let rest = shapeTarget
    openFirst()
    guard content != nil || isBoardOpen else { return false }
    pullSettle?.cancel()
    var instant = Transaction()
    instant.disablesAnimations = true
    withTransaction(instant) {
      settling = nil
      pullRest = rest
      pull = 1
      isPulling = true
    }
    pullArmed = false
    return true
  }

  /// 这一次推的全程：往上推是开始时量的；往下推是开好的形体比开之前高出多少（内容开出来以后才量得到，所以每次现算）
  private var travel: CGFloat {
    guard let pullRest else { return pullTravel }
    return max(openHeight - pullRest.frame.height, 1)
  }

  /// 推到了几成（0…1，往哪个方向推都是越大越接近「松手就收 / 就开」）
  private var pullProgress: CGFloat { pullRest == nil ? pull : 1 - pull }

  /// 手指往上（往下推着开时是往下）一共走了 distance：当场跟（不带动画）；推过 / 退回「松手就收」那一下给触感
  func pull(to distance: CGFloat) {
    guard isPulling else { return }
    let progress = Self.pulled(distance, travel: travel)
    var instant = Transaction()
    instant.disablesAnimations = true
    withTransaction(instant) { pull = pullRest == nil ? progress : 1 - progress }
    let armed = progress >= Self.pullCommit
    if armed != pullArmed {
      pullArmed = armed
      haptic()
    }
  }

  /// 松手：往上推够了接着缩进去（同双指上滑收起：挂着的提醒算「知道了」）、往下推够了落到开着的样子；不够的反过来
  func releasePull(speed: CGFloat) {
    guard isPulling else { return }
    isPulling = false
    // 推着的时候岛已经被收了（到点、别处收的）：没有要收的，回到 0 就是
    guard isOpen else { return resetPull() }
    let commits = Self.pullCommits(pullProgress, speed: speed)
    if pullRest != nil {
      // 往下推：够了开好；不够收回去——推了几成留着，形体从现在的样子接着缩（同往上推够了），下次打开前清
      if commits { return settleOpen(.island) }
      dismiss()
      // 下拉时到了提醒或提示，dismiss 会直接换上它。只有真的收起才保留退场进度。
      if content != nil || isBoardOpen { resetPull() }
      return
    }
    if commits {
      // 推了几成留着：形体从现在的样子接着缩（收起的目标不看它），内容带着现在的淡、糊退场；下次打开前清（resetPull）
      swipeAway()
      // 没真收（排着一条、挂着一条：dismiss 换上了它）：从推到的样子长回新的那一条。真收的时候 content 已经空了
      // （isOpen 要晚两帧才变，不能拿它认）
      if content != nil || isBoardOpen { withAnimation(Self.resize) { pull = 0 } }
      return
    }
    settleOpen(.pop)
  }

  /// 带一点弹地落到开着的样子：打开（点刘海、往下滑、往下推够了松手）走 island，往上推没推够弹回来走 pop。形体在 settling
  /// 的这半秒里走这一条（IslandView.curve），这时出场的内容也走它、按推了几成的那一套亮起来（IslandView.appear）
  func settleOpen(_ motion: Style.Motion) {
    pullSettle?.cancel()
    settling = motion
    withAnimation(motion.animation()) { pull = 0 }
    pullSettle = Task { [weak self] in
      try? await Task.sleep(for: .seconds(0.5))
      guard !Task.isCancelled else { return }
      self?.settling = nil
    }
  }

  /// 不跟了、当场回到 0（新的一条出来、推着的时候被收了）
  func resetPull() {
    pullSettle?.cancel()
    isPulling = false
    settling = nil
    pullArmed = false
    guard pull != 0 || pullRest != nil else { return }
    var instant = Transaction()
    instant.disablesAnimations = true
    withTransaction(instant) {
      pull = 0
      pullRest = nil
    }
  }
}
