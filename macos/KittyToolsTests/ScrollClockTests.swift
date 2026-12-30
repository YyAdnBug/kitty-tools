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

  @Test func modeAndBoundary() {
    let point = CGPoint(x: 0, y: 50)
    let original = ScrollClock.select(.classic, at: point, displays: screens)
    let sync = ScrollClock.select(.soft, at: point, displays: screens)
    #expect(1.0 / 75 == original.interval && original.displayID == nil)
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
    let early = clock.pulse(elapsed: clock.interval * 0.25)
    #expect(!early.emit)
    #expect(early.fallbackDelay > clock.interval)
    #expect(early.fallbackDelay < clock.timeout)
    let next = clock.pulse(elapsed: clock.interval * 1.25)
    #expect(next.emit)
    #expect(clock.timeout == next.fallbackDelay)
    #expect(clock.timeout > clock.interval * 2)
    #expect(clock.timeout <= ScrollSmoothing.Motion.maxStep)
  }
}
