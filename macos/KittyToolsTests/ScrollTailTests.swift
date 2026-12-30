import Foundation
import Testing

@testable import KittyTools

@MainActor
struct ScrollTailTests {
  typealias Motion = ScrollSmoothing.Motion

  private func replay(
    hz: Int, mode: ScrollSmoothing.Mode, input: (points: Int, tau: Double) = (40, 0.12)
  )
    -> [Int]
  {
    var motion = Motion()
    motion.add(dx: 0, dy: Double(input.points))
    var sequence = [Int]()
    while !motion.isIdle && sequence.count < 2 * hz {
      sequence.append(motion.step(dt: 1 / Double(hz), tau: input.tau, mode: mode).dy)
    }
    #expect(motion.isIdle)
    return sequence
  }

  @Test func softGlidePreview() {
    #expect(0 == SmoothScrollTab.glide(0, mode: .soft))
    for speed in [50, 80, 90, 100, 300] {
      let distance = 40 * speed / 100
      let sequence = replay(hz: 60, mode: .soft, input: (distance, 0.12))
      let frame = Int((SmoothScrollTab.glide(50, mode: .soft, speed: speed) * 60).rounded())
      #expect(sequence.prefix(frame).reduce(0, +) * 100 < distance * 95)
      #expect(sequence.prefix(frame + 1).reduce(0, +) * 100 >= distance * 95)
    }
  }

  @Test(arguments: [60, 75, 90, 120, 144, 165, 240])
  func tail(hz: Int) {
    let original = replay(hz: hz, mode: .classic)
    let soft = replay(hz: hz, mode: .soft)
    func longestGap(_ values: [Int]) -> Int {
      values.split(whereSeparator: { $0 != 0 }).map(\.count).max() ?? 0
    }
    #expect(40 == soft.reduce(0, +))
    #expect(soft.filter { $0 == 0 }.count < original.filter { $0 == 0 }.count)
    #expect(longestGap(soft) < longestGap(original))
    #expect(soft.count * 100 >= original.count * 85)
  }

  @Test(arguments: [60, 75, 90, 120, 144, 165, 240], [0.0416, 0.08, 0.12, 0.16, 0.2])
  func distanceAndOnset(hz: Int, tau: Double) {
    for points in [5, 10, 20, 30, 34, 35, 36, 40, 80, 120, 160, 480] {
      let original = replay(hz: hz, mode: .classic, input: (points, tau))
      let first = original.firstIndex { $0 != 0 }
      let output = replay(hz: hz, mode: .soft, input: (points, tau))
      #expect(points == output.reduce(0, +))
      #expect(first == output.firstIndex(where: { $0 != 0 }))
      #expect(output.count * 100 >= original.count * 85)
      #expect(output.count * 100 <= original.count * 115)
      if points < 35 { #expect(original == output) }
    }
  }

  @Test(arguments: [60, 75])
  func crispStopKeepsMovingUntilRest(hz: Int) {
    let crisp = replay(hz: hz, mode: .soft)
    #expect(!crisp.contains(0))
    #expect(1 == crisp.last)
    #expect(crisp.suffix(10).allSatisfy { $0 == 1 })
  }

  @Test(arguments: [60.0, 75.0], [-120.0, -40, 40, 80, 120])
  func noLateRebound(rate: Double, points: Double) {
    var motion = Motion()
    motion.add(dx: points, dy: -points)
    var frames = [Int]()
    let interval = 1 / rate
    while !motion.isIdle && frames.count < 120 {
      let jitter = frames.count.isMultiple(of: 2) ? 0.0003 : -0.0003
      let frame = motion.step(
        dt: interval + jitter, tau: 0.12, mode: .soft, nominalInterval: interval)
      #expect(frame.dx == -frame.dy)
      frames.append(frame.dx)
    }
    #expect(motion.isIdle)
    #expect(Int(points) == frames.reduce(0, +))
    #expect(frames.suffix(10).allSatisfy { abs($0) == 1 })
  }

  /// 模拟带系统加速的连续拨动。减速要持续到接近停止，避免再匀速滑行约三分之一秒。
  @Test(arguments: [60.0, 75.0], [1.0, -1.0])
  func acceleratedBurstSlowsThroughFinish(rate: Double, sign: Double) {
    var motion = Motion()
    let dt = 1 / rate
    var total = 0
    var speeds = [Double]()
    for distance in [40.0, 40, 140, 200] {
      motion.add(dx: 0, dy: distance * sign)
      for _ in 0..<2 {
        total += motion.step(dt: dt, tau: 0.12, mode: .soft).dy
      }
    }
    while !motion.isIdle && speeds.count < 120 {
      let before = motion.remainingY
      total += motion.step(dt: dt, tau: 0.12, mode: .soft).dy
      speeds.append(abs(before - motion.remainingY) / dt)
    }
    #expect(motion.isIdle)
    #expect(Int(sign * 420) == total)
    let slowEnd = speeds.reversed().prefix { $0 <= rate * 1.1 }
    #expect(Double(slowEnd.count) * dt < 0.18)
    #expect(Double(speeds.count) * dt > 0.5)
  }

  /// 最小距离配合慢速修饰键只有 5 点。两个轴分别判断，不受另一轴影响。
  @Test(arguments: [5.0, -10, 20, -34.9])
  func shortAxisKeepsOriginalCurve(points: Double) {
    for hz in [60.0, 75, 120, 240] {
      var original = Motion()
      original.add(dx: points, dy: 40)
      var soft = original
      var changedY = false
      for _ in 0..<Int(hz) {
        let a = original.step(dt: 1 / hz, tau: 0.12)
        let b = soft.step(dt: 1 / hz, tau: 0.12, mode: .soft)
        #expect(a.dx == b.dx && a.lines.x == b.lines.x)
        #expect(original.remainingX == soft.remainingX)
        changedY = changedY || a.dy != b.dy
        if original.isIdle && soft.isIdle { break }
      }
      #expect(changedY && original.isIdle && soft.isIdle)
    }
  }

  @Test func lastInputResetsTailEligibility() {
    var motion = Motion()
    motion.add(dx: 0, dy: 40)
    for _ in 0..<32 {
      _ = motion.step(dt: 1.0 / 120, tau: 0.12, mode: .soft)
    }
    motion.add(dx: 0, dy: 5)
    var original = motion
    for _ in 0..<120 {
      let a = original.step(dt: 1.0 / 120, tau: 0.12)
      let b = motion.step(dt: 1.0 / 120, tau: 0.12, mode: .soft)
      #expect(a.dy == b.dy && original.remainingY == motion.remainingY)
      if motion.isIdle { break }
    }
    #expect(original.isIdle && motion.isIdle)
  }

  @Test(arguments: [0.0, 0.0416, 0.12, 0.2], [ScrollSmoothing.Mode.classic, .soft])
  func irregularTiming(tau: Double, mode: ScrollSmoothing.Mode) {
    let intervals = [0.007, 0.012, 0.016, 0.08, 0.004]
    var motion = Motion()
    var x = 0
    var y = 0
    for i in 0..<200 {
      if [0, 2, 5, 8, 12].contains(i) { motion.add(dx: -40, dy: 80) }
      let step = motion.step(dt: intervals[i % intervals.count], tau: tau, mode: mode)
      #expect(step.dx <= 0 && step.dy >= 0)
      x += step.dx
      y += step.dy
    }
    #expect(motion.isIdle)
    #expect(-200 == x)
    #expect(400 == y)
  }

  @Test(arguments: [60, 75, 120, 144, 240], [0.9, 1.0, 1.5])
  func burstPreservesDistance(hz: Int, scale: Double) {
    var m = Motion()
    var total = 0
    var lines = 0
    let distances = [40.0, 40, 140, 200, 180]
    for i in 0..<(hz * 3) {
      if i % 3 == 0 && i / 3 < distances.count {
        let amount = scale * distances[i / 3]
        m.add(dx: amount, dy: -amount)
      }
      let dt = i == 17 ? 0.08 : 1 / Double(hz)
      let frame = m.step(dt: dt, tau: 0.12, mode: .soft)
      #expect(frame.dx >= 0 && frame.dy == -frame.dx)
      total += frame.dx
      lines += frame.lines.x
    }
    #expect(m.isIdle)
    #expect(Int(600 * scale) == total)
    #expect(Int(60 * scale) == lines)
  }

  @Test func switchDirectionAndTarget() {
    var motion = Motion()
    motion.add(dx: 0, dy: 3)
    _ = motion.step(dt: 0.01, tau: 0.12, mode: .soft)
    motion.add(dx: 0, dy: -5)
    #expect(-5 == motion.remainingY)
    motion.add(dx: 9, dy: 0, to: .init(pid: 42))
    #expect(0 == motion.remainingY)
    #expect(9 == motion.remainingX)
    #expect(9 == motion.step(dt: 0.01, tau: 0, mode: .soft).dx)
  }
}
