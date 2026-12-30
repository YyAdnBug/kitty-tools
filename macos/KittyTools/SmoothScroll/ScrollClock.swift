import CoreGraphics
import Foundation

/// 滚轮所在屏幕由最近一次接受的输入决定，惯性期间不追踪指针。
nonisolated struct ScrollClock: Equatable, Sendable {
  struct Display: Equatable, Sendable {
    let frame: CGRect
    let id: UInt32?
    let rate: Int
  }

  let interval: TimeInterval
  let displayID: UInt32?

  static func select(_ mode: ScrollSmoothing.Mode, at point: CGPoint, displays: [Display]) -> Self {
    guard mode == .soft, let screen = displays.first(where: { $0.frame.contains(point) })
    else {
      let fastest = displays.lazy.map(\.rate).max() ?? 60
      return Self(interval: 1 / Double(min(max(fastest, 60), 240)), displayID: nil)
    }
    let rate = screen.rate > 0 ? min(screen.rate, 240) : 60
    let id = screen.id == 0 ? nil : screen.id
    return Self(interval: 1 / Double(rate), displayID: id)
  }

  /// 同步信号紧跟首帧或定时器时不重复出帧，但也要推迟定时器。
  /// 否则同频定时器可能每次都抢先一步，让显示回调始终无法接管。
  func pulse(elapsed: TimeInterval) -> (emit: Bool, fallbackDelay: TimeInterval) {
    guard elapsed >= interval * 0.5 else { return (false, interval * 1.25) }
    return (true, timeout)
  }

  /// 信号中断后由原来的定时器接管。保留足够时间给可变刷新率屏幕。
  var timeout: TimeInterval { max(interval * 2.5, 1.0 / 30) }
}
