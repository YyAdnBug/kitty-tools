import CoreGraphics
import Foundation
import Testing

@testable import KittyTools

struct ScrollClockTests {
  private let screens = [
    ScrollClock.Display(frame: CGRect(x: 0, y: 0, width: 1440, height: 900), id: 1, rate: 60),
    ScrollClock.Display(
      frame: CGRect(x: -1920, y: -180, width: 1920, height: 1080), id: 2, rate: 75),
  ]

  /// 经典：几块屏刷新率一样时还是定时器，不一样时和柔和一样跟所在的那块；不在任何一块屏上时按最快的
  @Test func classicFollowsScreenOnlyWhenRatesDiffer() {
    let point = CGPoint(x: 0, y: 50)
    let same = screens.map { ScrollClock.Display(frame: $0.frame, id: $0.id, rate: 100) }
    #expect(
      ScrollClock.select(.classic, at: point, displays: same)
        == ScrollClock(interval: 1.0 / 100, displayID: nil))
    #expect(
      ScrollClock.select(.classic, at: point, displays: screens)
        == ScrollClock.select(.soft, at: point, displays: screens))
    #expect(
      ScrollClock.select(.classic, at: CGPoint(x: 9999, y: 0), displays: screens)
        == ScrollClock(interval: 1.0 / 75, displayID: nil))
  }

  @Test func modeAndBoundary() {
    let point = CGPoint(x: 0, y: 50)
    let sync = ScrollClock.select(.soft, at: point, displays: screens)
    #expect(1.0 / 60 == sync.interval && sync.displayID == 1)
    let left = ScrollClock.select(.soft, at: CGPoint(x: -1, y: -60), displays: screens)
    #expect(1.0 / 75 == left.interval && left.displayID == 2)
  }

  @Test func layoutChange() {
    let point = CGPoint(x: -1, y: 0)
    let old = ScrollClock.select(.soft, at: point, displays: screens)
    let moved = ScrollClock.Display(frame: screens[1].frame, id: 3, rate: 75)
    let new = ScrollClock.select(.soft, at: point, displays: [moved])
    #expect(old != new && new.displayID == 3)
    let removed = ScrollClock.select(.soft, at: point, displays: [screens[0]])
    #expect(removed.displayID == nil && removed.interval == 1.0 / 60)
    #expect(removed == ScrollClock.select(.soft, at: point, displays: []))
  }

  @Test func missingIdentityAndRate() {
    let invalid = ScrollClock.Display(frame: screens[0].frame, id: 0, rate: 0)
    let fallback = ScrollClock.select(.soft, at: .zero, displays: [invalid])
    #expect(fallback.displayID == nil && fallback.interval == 1.0 / 60)
    let unknown = ScrollClock.Display(frame: screens[0].frame, id: nil, rate: 50)
    let timer = ScrollClock.select(.soft, at: .zero, displays: [unknown])
    #expect(timer.displayID == nil && timer.interval == 1.0 / 50)
  }

  @Test(arguments: [60, 75, 120, 144, 240])
  func pulseTiming(rate: Int) {
    let clock = ScrollClock(interval: 1 / Double(rate), displayID: 1)
    let expectedOffset = clock.interval * ScrollClock.deliveryPhase
    #expect(expectedOffset == clock.deliveryOffset)

    let early = clock.pulse(elapsed: clock.interval * 0.1)
    #expect(!early.emit)
    #expect(0 == early.delay)
    #expect(early.fallbackDelay > clock.interval + expectedOffset)
    #expect(early.fallbackDelay < clock.timeout)

    // 加上投递偏移后已超过半帧，安排偏移投递
    let shifted = clock.pulse(elapsed: clock.interval * 0.25)
    #expect(shifted.emit)
    #expect(expectedOffset == shifted.delay)
    #expect(clock.timeout == shifted.fallbackDelay)

    // 稳态（上帧偏移出帧后，距下一显示回调约 0.7 个周期）
    let steady = clock.pulse(elapsed: clock.interval * (1 - ScrollClock.deliveryPhase))
    #expect(steady.emit)
    #expect(expectedOffset == steady.delay)
    #expect(clock.timeout == steady.fallbackDelay)
    #expect(clock.timeout > clock.interval * 2)
    #expect(clock.timeout <= ScrollSmoothing.Motion.maxStep)

    // 定时回退时钟不叠加偏移
    let timerOnly = ScrollClock(interval: 1 / Double(rate), displayID: nil)
    #expect(0 == timerOnly.deliveryOffset)
    let timerEarly = timerOnly.pulse(elapsed: timerOnly.interval * 0.25)
    #expect(!timerEarly.emit)
    #expect(0 == timerEarly.delay)
  }
}
