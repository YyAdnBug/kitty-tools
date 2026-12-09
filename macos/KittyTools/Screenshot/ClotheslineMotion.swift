// 晾衣绳的动作（2026-12-09 重做第 1 批；拍板页 https://claude.ai/artifact/3XbxGtxoRiK412iwTMkm5U D1、
// 演示 https://claude.ai/artifact/4GGoNWiwg6Wyb2sEGxsXW3 里用户看过的那组参数）：绳子本身是一条静止的弧线，动全在几根弹簧上——
// ① 每张卡是挂在夹子上的小摆：角度是一根阻尼弹簧，静下来停在自己那一点小歪上。被接住时按飞过来的横向速度起摆，
//    拷贝时轻晃，沿绳子滑到新位置时被横向加速度带着晃；
// ② 卡片落在哪、取下哪，绳子那儿鼓一个包（高斯形状 × sin 包络，两端钉死）往下压 / 往上弹，再回到 0；
// ③ 绳子滑下来是受重力往下掉，到位那一刻被两头拉住：整根往下一沉再弹回（同样是弹簧），卡片交替晃一下。
// 原来那套 verlet 质点绳子（ClotheslineRope）调得太紧：挂上去摆幅不到 1°，交接时卡片还按最近的质点横跳 9 点、一下歪 9°，整个删了。
// 全部弹簧静下来就算停（调用方停表，Whisker §8：不能有常驻的循环动画）。纯值类型、nonisolated：配单测，截图自检直接 settle。
// 坐标是面板内、原点左上、y 向下（同 SwiftUI）；角度是弧度、顺时针为正（绕夹子转，卡片下沿往左摆是正）。

import CoreGraphics
import Foundation

nonisolated struct ClotheslineMotion: Equatable {
  // MARK: 参数（演示里的默认值）

  /// 被接住时第一下摆多大：横向速度 200 点/秒以上给满，再慢也给八成（第 4 批屏上实录：原来给六成、起摆的初速度
  /// 又没算阻尼，实测只摆 7° 多，拍板要至少 8°）
  static let swingMax = 12 * Double.pi / 180
  static let swingFloor = 0.8
  /// 摆一下多久、阻尼比（0.33：摆两三下，一秒多就看不出动了；第 4 批屏上实录：0.3 时摆满 12° 要 1.5 秒才停，拍板要 1.5 秒内）
  static let swingPeriod = 0.8
  static let swingDamping = 0.33
  /// 从 0 起、带着初速度 v 摆，有阻尼时第一下只到 v / ω 的这么多（ζ = 0.33 时约 0.65）：起摆的初速度除以它，第一下就是要的那么大
  static let firstPeak: Double = {
    let rest = (1 - swingDamping * swingDamping).squareRoot()
    return exp(-swingDamping / rest * atan(rest / swingDamping))
  }()
  /// 离静止角最多偏多少：滑得很猛时也不会翻过去
  static let swingLimit = 0.3
  /// 拷贝时轻晃一下
  static let copyNudge = 3 * Double.pi / 180
  /// 掉到位时每张卡晃多少（左右交替，按编号在这个范围里取：同一张每次一样，截图自检才稳）
  static let landNudge = (2 * Double.pi / 180)...(3.5 * Double.pi / 180)
  /// 摆长（夹子到卡片中心）和「沿绳子滑过去被带着晃」的系数
  static let pivot = 52.0
  static let coupling = 0.04
  /// 卡片落上来绳子被砸下去多少（点）、那一个包多宽（高斯的 σ）、弹回来的快慢
  static let dip = 10.0
  static let bumpWidth = 95.0
  static let ropePeriod = 0.5
  static let ropeDamping = 0.3
  /// 取下时绳子往上弹（砸下去的这么多倍）
  static let releaseLift = 0.6
  /// 滑下来的重力（点/秒²）；到位时整根绳子一沉多少、弹回来的快慢
  static let gravity = 3600.0
  static let sink = 10.0
  static let sinkPeriod = 0.42
  static let sinkDamping = 0.28
  /// 沿绳子滑到新位置（取下一张、别的补位）：和 glide 一样快，几乎不冲过头
  static let slidePeriod = 0.35
  static let slideDamping = 0.9
  /// 积分步长：一帧拆成几小步走（最快的弹簧周期 0.35 s，1/240 s 一步稳定）
  static let step = 1.0 / 240
  /// 一帧最多算多长：卡了很久之后别一口气补一大串
  static let maxFrame = 1.0 / 20

  // MARK: 状态

  /// 一根阻尼弹簧：value 往 target 回（给周期和阻尼比，半隐式欧拉一步）；返回这一步的加速度
  struct Spring: Equatable {
    var value: Double
    var velocity: Double = 0

    @discardableResult mutating func advance(
      _ h: Double, toward target: Double, period: Double, damping: Double, force: Double = 0
    ) -> Double {
      let omega = 2 * Double.pi / period
      let acceleration =
        -omega * omega * (value - target) - 2 * damping * omega * velocity + force
      velocity += acceleration * h
      value += velocity * h
      return acceleration
    }
  }

  /// 挂着的一张：夹子在绳子上的 x（往 target 滑）、绕夹子的角度（往 tilt 回）
  struct Card: Equatable {
    var x: Spring
    var target: Double
    var angle: Spring
    var tilt: Double
  }

  /// 绳子上鼓的一个包：在哪一段的哪个 x、压下去多少（正 = 往下）
  struct Bump: Equatable {
    var x: Double
    var segment: Int
    var depth: Spring
  }

  /// 正在往下掉：离到位还有多高（点，往上为正）、下落速度
  struct Fall: Equatable {
    var height: Double
    var speed: Double = 0
  }

  private(set) var cards: [UUID: Card] = [:]
  private(set) var bumps: [Bump] = []
  private(set) var sinking = Spring(value: 0)
  private(set) var fall: Fall?

  // MARK: 摆上、拿掉

  /// 摆上一张：新的直接静止在排好的位置；已经在的只换目标，沿绳子滑过去
  mutating func place(_ id: UUID, at target: Double, tilt: Double) {
    guard var card = cards[id] else {
      cards[id] = Card(
        x: Spring(value: target), target: target, angle: Spring(value: tilt), tilt: tilt)
      return
    }
    card.target = target
    card.tilt = tilt
    cards[id] = card
  }

  /// 直接摆到目标上（不滑）：换了一边的（固定的挪到最左）不横穿整块屏
  mutating func snap(_ id: UUID) {
    guard var card = cards[id] else { return }
    card.x = Spring(value: card.target)
    cards[id] = card
  }

  /// 只留这几张（取下的、挂不下的拿掉）
  mutating func keep(only ids: Set<UUID>) {
    cards = cards.filter { ids.contains($0.key) }
  }

  /// 接住一张：夹子落在 x、卡片正着（飞过来时是正的，起摆从 0 开始，和飞行卡片的最后一帧对得上），
  /// 带着飞过来的速度（点/秒，y 向下）——横向的变成起摆（往左飞来就往左摆），往下的把绳子砸下去。
  /// 不是飞过来的（没有封面的录制、GIF）给 .zero：照样摆一下、轻轻压一下
  mutating func catchCard(
    _ id: UUID, at x: Double, target: Double, tilt: Double, velocity: CGVector, segment: Int
  ) {
    let omega = 2 * Double.pi / Self.swingPeriod
    let swing = Self.swingMax * min(max(abs(velocity.dx) / 200, Self.swingFloor), 1)
    cards[id] = Card(
      x: Spring(value: x), target: target,
      angle: Spring(
        value: 0, velocity: (velocity.dx < 0 ? 1 : -1) * swing * omega / Self.firstPeak),
      tilt: tilt)
    let rope = 2 * Double.pi / Self.ropePeriod
    let blow = min(max(velocity.dy / 300, 0.5), 1)
    bumps.append(
      Bump(x: x, segment: segment, depth: Spring(value: 0, velocity: Self.dip * rope * blow)))
  }

  /// 取下：那儿的绳子往上一弹（卡片自己的离场是视图的过渡，不在这里）
  mutating func release(at x: Double, segment: Int) {
    let rope = 2 * Double.pi / Self.ropePeriod
    bumps.append(
      Bump(
        x: x, segment: segment,
        depth: Spring(value: 0, velocity: -Self.dip * rope * Self.releaseLift)))
  }

  /// 轻晃一下（拷贝）：给角速度一个冲量，摆起来大约 angle 那么大
  mutating func nudge(_ id: UUID, by angle: Double) {
    cards[id]?.angle.velocity += angle * 2 * Double.pi / Self.swingPeriod
  }

  /// 从 height 那么高（面板上沿往上，藏在菜单栏后面）开始受重力往下掉
  mutating func startFalling(from height: Double) {
    fall = Fall(height: max(height, 0))
  }

  // MARK: 读

  /// 整块还在上面多高（点，往上为正；没在掉是 0）
  var lifted: Double { fall?.height ?? 0 }

  func x(of id: UUID) -> Double? { cards[id]?.x.value }
  func angle(of id: UUID) -> Double? { cards[id]?.angle.value }

  /// 绳子在 x 处此刻被压下去多少（点，往下为正）：这一段上的几个包 + 整根一沉。span 是这一段的两端
  func ropeOffset(at x: Double, segment: Int, span: ClosedRange<Double>) -> Double {
    let length = span.upperBound - span.lowerBound
    guard length > 0 else { return 0 }
    let t = min(max((x - span.lowerBound) / length, 0), 1)
    var offset = sinking.value * 4 * t * (1 - t)
    let ends = sin(Double.pi * t)
    for bump in bumps where bump.segment == segment {
      let distance = (x - bump.x) / Self.bumpWidth
      offset += bump.depth.value * exp(-distance * distance) * ends
    }
    return offset
  }

  /// 全都静下来了（调用方据此停表）
  var isAtRest: Bool {
    fall == nil && bumps.isEmpty && Self.still(sinking, at: 0, distance: 0.02, speed: 0.2)
      && cards.values.allSatisfy {
        Self.still($0.x, at: $0.target, distance: 0.05, speed: 0.5)
          && Self.still($0.angle, at: $0.tilt, distance: 0.0005, speed: 0.005)
      }
  }

  private static func still(_ spring: Spring, at target: Double, distance: Double, speed: Double)
    -> Bool
  {
    abs(spring.value - target) < distance && abs(spring.velocity) < speed
  }

  // MARK: 走

  /// 走 dt 秒（按真过去的时间走，帧率掉了也一样快；一帧最多补 maxFrame）
  mutating func advance(by dt: Double) {
    var left = min(max(dt, 0), Self.maxFrame)
    while left > 1e-9 {
      let h = min(Self.step, left)
      left -= h
      advanceOnce(h)
    }
    bumps.removeAll { abs($0.depth.value) < 0.02 && abs($0.depth.velocity) < 0.2 }
  }

  private mutating func advanceOnce(_ h: Double) {
    if var falling = fall {
      falling.speed += Self.gravity * h
      falling.height -= falling.speed * h
      if falling.height <= 0 {
        fall = nil
        land(speed: falling.speed)
      } else {
        fall = falling
      }
    }
    for index in bumps.indices {
      bumps[index].depth.advance(
        h, toward: 0, period: Self.ropePeriod, damping: Self.ropeDamping)
    }
    sinking.advance(h, toward: 0, period: Self.sinkPeriod, damping: Self.sinkDamping)
    for id in Array(cards.keys) {
      guard var card = cards[id] else { continue }
      let pull = card.x.advance(
        h, toward: card.target, period: Self.slidePeriod, damping: Self.slideDamping)
      card.angle.advance(
        h, toward: card.tilt, period: Self.swingPeriod, damping: Self.swingDamping,
        force: -Self.coupling * pull / Self.pivot)
      // 顶到上限：停在那儿、往外的速度清掉（不然一直贴着上限）
      let low = card.tilt - Self.swingLimit
      let high = card.tilt + Self.swingLimit
      if card.angle.value < low || card.angle.value > high {
        card.angle.value = min(max(card.angle.value, low), high)
        card.angle.velocity = 0
      }
      cards[id] = card
    }
  }

  /// 掉到位：两头把绳子拉住，整根往下一沉（掉得越快沉得越多，最少一半），挂着的卡左右交替晃一下
  private mutating func land(speed: Double) {
    let omega = 2 * Double.pi / Self.sinkPeriod
    sinking.velocity += Self.sink * omega * min(max(speed / 1000, 0.5), 1)
    let swing = 2 * Double.pi / Self.swingPeriod
    let order = cards.sorted { $0.value.target < $1.value.target }.map(\.key)
    for (index, id) in order.enumerated() {
      let range = Self.landNudge
      let amount = range.lowerBound + (range.upperBound - range.lowerBound) * Self.fraction(id)
      cards[id]?.angle.velocity += (index.isMultiple(of: 2) ? 1 : -1) * amount * swing
    }
  }

  /// 编号散成 0…1（同一张每次一样）
  static func fraction(_ id: UUID) -> Double {
    var hash: UInt64 = 0xCBF2_9CE4_8422_2325
    for byte in withUnsafeBytes(of: id.uuid, Array.init) {
      hash = (hash ^ UInt64(byte)) &* 0x0100_0000_01B3
    }
    return Double(hash % 10_000) / 10_000
  }

  /// 直接跑到静止（截图自检、减弱动态效果）
  mutating func settle() {
    fall = nil
    bumps = []
    sinking = Spring(value: 0)
    for id in Array(cards.keys) {
      guard var card = cards[id] else { continue }
      card.x = Spring(value: card.target)
      card.angle = Spring(value: card.tilt)
      cards[id] = card
    }
  }
}
