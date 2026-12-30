// 平滑滚动按什么节奏出帧（纯函数，ScrollClockTests 锁住；PR #128 hesier，2026-12-30）：跟哪块屏、隔多久、要不要等它的刷新信号。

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

  /// 柔和一直跟所在那块屏的刷新信号。经典只在几块屏刷新率不一样时才跟：按最快那块出帧，慢的屏上一帧收到一个或两个，走得一快一慢
  /// （100 Hz 旁边的 60 Hz 屏上相邻两帧差四成多，算出来的；只换成 60 Hz 的定时器还是会和刷新错开，要跟信号）。一样时照旧用定时器
  static func select(_ mode: ScrollSmoothing.Mode, at point: CGPoint, displays: [Display]) -> Self {
    let fastest = displays.lazy.map(\.rate).max() ?? 60
    guard mode == .soft || displays.contains(where: { $0.rate != fastest }),
      let screen = displays.first(where: { $0.frame.contains(point) })
    else {
      return Self(interval: 1 / Double(min(max(fastest, 60), 240)), displayID: nil)
    }
    let rate = screen.rate > 0 ? min(screen.rate, 240) : 60
    let id = screen.id == 0 ? nil : screen.id
    return Self(interval: 1 / Double(rate), displayID: id)
  }

  /// 相对显示回调的投递相位比例：错开 WindowServer 每帧冲刷边界，减少微小抖动导致的空帧与双事件帧。
  static let deliveryPhase = 0.3

  /// 跟随显示同步时，回调后延迟这一段再投递；定时回退路径不额外延迟。
  var deliveryOffset: TimeInterval { displayID == nil ? 0 : interval * Self.deliveryPhase }

  /// 同步信号紧跟首帧或定时器时不重复出帧，但也要推迟定时器。
  /// 否则同频定时器可能每次都抢先一步，让显示回调始终无法接管。
  func pulse(elapsed: TimeInterval) -> (
    emit: Bool, delay: TimeInterval, fallbackDelay: TimeInterval
  ) {
    let delay = deliveryOffset
    guard elapsed + delay >= interval * 0.5 else {
      return (false, 0, interval * 1.25 + delay)
    }
    return (true, delay, timeout)
  }

  /// 信号中断后由原来的定时器接管。保留足够时间给可变刷新率屏幕。
  var timeout: TimeInterval { max(interval * 2.5, 1.0 / 30) }
}
