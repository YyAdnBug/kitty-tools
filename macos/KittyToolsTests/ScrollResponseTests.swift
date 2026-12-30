import Foundation
import Testing

@testable import KittyTools

@MainActor
struct ScrollResponseTests {
  typealias Motion = ScrollSmoothing.Motion

  @Test func onlyDiscreteInputUsesFilter() {
    var settings = ScrollSmoothing.Settings()
    #expect(.classic == settings.mode(for: .init(dy: 1)))
    settings.mode = .soft
    #expect(.soft == settings.mode(for: .init(dy: 1)))
    #expect(.classic == settings.mode(for: .init(continuous: true, wheelMouse: true, py: 5)))
    #expect(.classic == settings.mode(for: .init(continuous: true, phased: true)))
    settings.strength = 0
    #expect(.classic == settings.mode(for: .init(dy: 1)))
  }

  /// 固定每 47 ms 拨一格，交替使用慢拨和快速拨动距离。只比较稳定滚动期间的突变。
  private func sustained(_ mode: ScrollSmoothing.Mode, hz: Int)
    -> Int
  {
    var motion = Motion()
    let dt = 1 / Double(hz)
    let distances = [40, 40, 145, 190, 40, 40, 130, 240]
    var inputs = 0
    var expected = 0
    var actual = 0
    var changes = [Int]()
    var last = 0
    for tick in 0..<(3 * hz) {
      if Double(tick) * dt >= Double(inputs) * 0.047 {
        let points = distances[inputs % distances.count]
        motion.add(dx: -Double(points), dy: 0)
        expected -= points
        inputs += 1
      }
      let step = motion.step(dt: dt, tau: 0.12, mode: mode).dx
      if tick > hz / 2 { changes.append(abs(step - last)) }
      actual += step
      last = step
    }
    for _ in 0..<(2 * hz) where !motion.isIdle {
      actual += motion.step(dt: dt, tau: 0.12, mode: mode).dx
    }
    #expect(motion.isIdle)
    #expect(expected == actual)
    return changes.reduce(0, +)
  }

  @Test(arguments: [60, 75, 120, 144])
  func steadierDuringInput(hz: Int) {
    let baseline = sustained(.classic, hz: hz)
    #expect(sustained(.soft, hz: hz) < baseline)
  }

  @Test func reversalAndTargetChange() {
    let mode = ScrollSmoothing.Mode.soft
    var motion = Motion()
    motion.add(dx: 0, dy: 400)
    _ = motion.step(dt: 0.016, tau: 0.12, mode: mode)
    motion.add(dx: 0, dy: -80)
    #expect(-80 == motion.remainingY)
    motion.add(dx: 40, dy: 0, to: .init(pid: 123))
    #expect(0 == motion.remainingY)
    #expect(40 == motion.step(dt: 0.01, tau: 0, mode: mode).dx)
    #expect(motion.isIdle)
  }
}
