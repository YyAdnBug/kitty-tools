// 触控板手势插件的识别（issue #59 第 2 批，PLAN §10「触控板手势」）：一个设备上三到五根手指的轻点、长按，单指在四个角的轻点，
// 单指顺着四条边的滑动（2026-11-30 E1）（FingerGesture），和同一种轻点连着两下算双击（TapSequence）。
// 改写自 Trackpad Edges（https://github.com/Jiao77/trackpad-edges，Copyright (c) 2026 Jiao77，MIT 许可，许可全文随包在
// Resources/trackpad-gestures-LICENSE.txt）的 Gesture.swift / TapSequence：多指的轻点 / 长按 / 双击、角落的轻点 / 双击（他的
// Contact.corner、Gesture.update 里的 corner）、边缘滑动（他的 Edge、Gesture.update 里的 slide）；阈值和判断的先后照他的，
// 按本仓库的写法重写。
// - 轻点：第一根手指落下后 0.34 s 内全抬起来；中途有一根离起点横向超过 0.035、纵向超过 0.05（归一化的触控板坐标）就不算。
//   手指数按同时按着最多的那一刻算，而且一共只碰过这么多根（抬起一根又落下另一根的不算）；一根根抬起来也算。
// - 角落：一共只碰过一根手指，落在某个角（两个方向都在边上 9% 以内，y = 1 是触控板上沿）、一直没出那个角，其余同轻点。
//   角落不认长按（拇指搭在角上一会儿就算了，2026-11-28 角落拍板）。
// - 长按：那么多根手指都按着、没挪过，同一个候选连着 0.55 s（候选变了——多落下一根、抬起一根——从那一帧重新算）；一下只算一次，
//   长按过的那一下抬起来不再算轻点。手指停着时帧也一直来，所以长按直接看帧的时间，不另起定时器（他是主线程上的定时器）。
// - 边缘滑动：一根手指刚落下就在某条边上（离边 6.5% 以内、不在角上——角先认），而且这条边设了动作，就开一段候选；顺着边挪够
//   min(0.022, 每步距离)、顺着的比横着的多，才认成滑动（这一下从此不算轻点、角落）；还没认出来就横着挪过 0.038 而且比顺着的多，
//   这段候选作废（当普通的挪指针）。认出来以后每顺着边走满一步距离交一次「走了几步」（往上、往右是正）；离开这条边（离边超过 14%）、
//   落下第二根手指 = 停下、不算数（commit false），抬起来 = 停下（commit true）。调用方说这一段不许了（allowed false：快进快退开着时
//   前台换了 App，他的 slideAllowed）也停下、不算数，抬起来那一下的 commit 照它。
// - 打字、按着鼠标键时（busy，第七轮体检 E9）：一根手指落下时正在打字（最近 1 秒按过键）或者鼠标键按着，这一下不开角落、不开滑动
//   ——打字时手掌搭在触控板边上会开出滑动（钉住指针，外接鼠标也动不了）、角落轻点；认出滑动的那一刻鼠标键按着（按下去拖着沿边走）
//   候选作废。只在这两个时刻问（调用方查系统的按键 / 按钮状态，跨进程），不每帧问；多指的轻点、长按不归它管。
// - 双击：同一个设备、同样手指数（同一个角）的两下轻点，第二下在第一下之后 0.29 s 内（他的还按前台 App 分开，这里不分）。
// 都是纯的、时间从外面给：FingerGesture 在框架线程上的 Mutex 里跑，TapSequence 在主线程上跑；他的自检（GestureChecks.swift
// 里多指、角落、边缘的那几条）照搬进了 TrackpadGesturesTests。

/// 一个设备上正在做的那一下（他的 Gesture，只留多指和角落）。**nonisolated**：在框架线程上的 Mutex 里跑（G1）
nonisolated struct FingerGesture {
  /// 触控板的四个角（他的 PressTarget 里角落那四个）；原始值写进偏好，别改
  nonisolated enum Corner: String, CaseIterable, Hashable, Sendable {
    case topLeft, topRight, bottomLeft, bottomRight

    /// 两个方向都在边上这么多以内（归一化坐标）算在角上
    static let zone = 0.09

    /// 这个点在哪个角（他的 Contact.corner）；y = 1 是触控板上沿
    init?(x: Double, y: Double) {
      let left = x <= Self.zone
      let right = x >= 1 - Self.zone
      let top = y >= 1 - Self.zone
      let bottom = y <= Self.zone
      switch (left, right, top, bottom) {
      case (true, _, true, _): self = .topLeft
      case (_, true, true, _): self = .topRight
      case (true, _, _, true): self = .bottomLeft
      case (_, true, _, true): self = .bottomRight
      default: return nil
      }
    }
  }

  /// 触控板的四条边（他的 Edge）；原始值写进偏好的键名（EdgeSlide），别改
  nonisolated enum Edge: String, CaseIterable, Hashable, Sendable {
    case left, right, top, bottom

    /// 一根手指落在哪条边上（他的 Edge.startingAt）：离边 6.5% 以内；角上的不算（角先认）
    init?(startingAt x: Double, y: Double) {
      guard Corner(x: x, y: y) == nil else { return nil }
      if x <= 0.065 {
        self = .left
      } else if x >= 0.935 {
        self = .right
      } else if y >= 0.935 {
        self = .top
      } else if y <= 0.065 {
        self = .bottom
      } else {
        return nil
      }
    }

    /// 滑着时还在这条边上（他的 remainsInside：离边 14% 以内）
    func keeps(x: Double, y: Double) -> Bool {
      switch self {
      case .left: x <= 0.14
      case .right: x >= 0.86
      case .top: y >= 0.86
      case .bottom: y <= 0.14
      }
    }

    /// 从起点挪到这里，顺着边走了多远、横着离开了多远（带正负：往上、往右是正）
    func distance(from start: (x: Double, y: Double), to end: (x: Double, y: Double)) -> (
      along: Double, across: Double
    ) {
      let dx = end.x - start.x
      let dy = end.y - start.y
      return self == .top || self == .bottom ? (dx, dy) : (dy, dx)
    }
  }

  /// 这个设备上的边缘滑动走到哪了（钉指针看它，EdgePointer）
  enum SlidePhase: Equatable, Sendable {
    case none
    /// 落在设了动作的边上，还没认出是滑动
    case pending
    case sliding
  }

  enum Event: Equatable, Sendable {
    case tap(fingers: Int)
    case hold(fingers: Int)
    /// 单指在角上轻点
    case corner(Corner)
    /// 边缘滑动又走了几步（往上、往右是正；不会是 0）
    case slide(Edge, steps: Int)
    /// 边缘滑动停了：抬起来是 commit，离开这条边、落下第二根手指、不许了不是（切换 App 照它定换不换过去）
    case slideEnded(Edge, commit: Bool)
  }

  static let tapDuration = 0.34
  static let holdDuration = 0.55
  /// 手指离起点超过这么多（归一化坐标）就不算轻点、长按
  static let slopX = 0.035
  static let slopY = 0.05
  static let fingerCounts = 3...5
  /// 边缘滑动：认出来之前横着挪过这么多（而且比顺着的多）就作废；顺着挪够 min(这个, 每步距离) 才认
  static let slideAbort = 0.038
  static let slideStart = 0.022

  /// 一段边缘滑动（他的 Gesture.Slide）
  private struct Slide {
    let edge: Edge
    /// 每步多远（归一化）
    let step: Double
    let id: Int32
    let start: (x: Double, y: Double)
    /// 已经交出去的那几步一共多远
    var emitted = 0.0
    var recognized = false
  }

  private var origins: [Int32: (x: Double, y: Double)] = [:]
  private var started = 0.0
  /// 同时按着最多的那一刻有几根
  private var peak = 0
  /// 这一帧按着几根
  private var count = 0
  private var still = true
  /// 长按已经算过了（或者被按下去的点按认领了）
  private var consumed = false
  /// 被按下去的点按认领过：手指不离开、连按第二下时还能再认领（不然第二下漏给前台 App、带着连击数 2，在访达里就是双击打开）
  private var pressed = false
  private var candidate: Int?
  private var candidateSince = 0.0
  /// 第一根手指落在的角；那根手指出了这个角、又落下别的手指就清掉
  private var corner: Corner?
  private var slide: Slide?

  var idle: Bool { origins.isEmpty }

  var slidePhase: SlidePhase {
    guard let slide else { return .none }
    return slide.recognized ? .sliding : .pending
  }

  /// 正在滑（或候选）的是哪条边
  var slideEdge: Edge? { slide?.edge }

  /// 按手指数算的那一种：同时按着最多的那一刻有三到五根，而且一共就碰过这么多根
  private var fingers: Int? {
    guard peak == origins.count, Self.fingerCounts.contains(peak) else { return nil }
    return peak
  }

  /// 长按的候选（他的 holdTarget）：没挪过、还没算过长按、那么多根手指都还按着
  var holdCandidate: Int? {
    guard still, !consumed, count == peak else { return nil }
    return fingers
  }

  /// 这几根手指按下去了（他的 consumePress，E3）：正是长按的候选时记成用掉了——抬起来不再算轻点、按久了不再算长按，那一下由
  /// 按下去的点按算（EdgePointer 吞掉点按、抬起时交一次轻点）；手指没离开又按一下的也认（长按算过了的不认）。返回几根手指，不是 nil
  mutating func consumePress() -> Int? {
    guard let fingers = pressCandidate else { return nil }
    consumed = true
    pressed = true
    return fingers
  }

  /// 按下去的点按能不能认领（consumePress 之前看）：同长按的候选，另加「被点按认领过的还能再认」
  var pressCandidate: Int? {
    guard still, count == peak, !consumed || pressed else { return nil }
    return fingers
  }

  /// 还没挪过（认领了的点按抬起时看：按着拖过的不算轻点）
  var isStill: Bool { still }

  /// 喂一帧（时间是框架给的，秒）：全抬起来的那一帧可能是轻点、滑动停了，按着的那几帧可能到了长按、滑动走了几步。
  /// slides：设了动作的边和每步多远（归一化），只有它们开得了滑动；allowed false = 正在滑的这一段不许了（停下、不算数）；
  /// busy：此刻在打字或者鼠标键按着（E9），只在一根手指落在角上 / 设了动作的边上、认出滑动的那一刻问
  mutating func update(
    _ touches: [TouchPoint], at time: Double, slides: [Edge: Double] = [:], allowed: Bool = true,
    busy: () -> Bool = { false }
  ) -> Event? {
    // 只认真按在面上的（3 = 刚碰上、4 = 按着；悬着、正在离开的不算）、坐标在面内的（同他的驱动）
    let touching = touches.filter {
      ($0.state == 3 || $0.state == 4) && (0...1).contains($0.x) && (0...1).contains($0.y)
    }
    count = touching.count
    guard !touching.isEmpty else {
      if let slide, slide.recognized {
        self = FingerGesture()
        return .slideEnded(slide.edge, commit: allowed)
      }
      let quick = still && !consumed && time - started <= Self.tapDuration
      let event: Event? =
        if !quick {
          nil
        } else if let fingers {
          .tap(fingers: fingers)
        } else if peak == 1, origins.count == 1, let corner {
          .corner(corner)
        } else {
          nil
        }
      self = FingerGesture()
      return event
    }
    // 单指的一下还没等到全抬起来的那一帧，下一下就落下了：快快点两下时前一根还在「正在离开」，后一根已经碰上，中间没有一帧是空的
    // （2026-11-28 真机探针：角上双击被认成了一下 0.35 s 的按着）。换了一根手指 = 前一下已经抬起来了：按抬起算完它，再从这一帧起算新的
    if peak == 1, origins.count == 1, touching.count == 1, origins[touching[0].id] == nil {
      let lifted = update([], at: time, slides: slides, allowed: allowed, busy: busy)
      let next = update(touches, at: time, slides: slides, busy: busy)
      return lifted ?? next
    }
    if origins.isEmpty {
      started = time
      let first = touching[0]
      let single = touching.count == 1
      corner = single ? Corner(x: first.x, y: first.y) : nil
      let edge = single ? Edge(startingAt: first.x, y: first.y) : nil
      let step = edge.flatMap { slides[$0] }
      // 落在角上、设了动作的边上时才问在不在打字（E9）：在打字就当普通挪指针
      if corner != nil || step != nil, busy() {
        corner = nil
      } else if let edge, let step {
        slide = Slide(edge: edge, step: step, id: first.id, start: (first.x, first.y))
      }
    }
    if corner != nil, touching.count != 1 || Corner(x: touching[0].x, y: touching[0].y) != corner {
      corner = nil
    }
    peak = max(peak, count)
    for touch in touching {
      let origin = origins[touch.id] ?? (touch.x, touch.y)
      origins[touch.id] = origin
      if abs(touch.x - origin.x) > Self.slopX || abs(touch.y - origin.y) > Self.slopY {
        still = false
      }
    }
    // 滑动只有一根手指，长按要三根以上：同一帧里不会两样都有
    let slid = advanceSlide(touching, allowed: allowed, busy: busy)
    let current = holdCandidate
    if current != candidate {
      candidate = current
      candidateSince = time
    }
    guard let current, time - candidateSince >= Self.holdDuration else { return slid }
    consumed = true
    return .hold(fingers: current)
  }

  /// 边缘滑动往前走一帧（他的 Gesture.update 后半段）：没有、刚作废、没走满一步都是 nil
  private mutating func advanceSlide(_ touching: [TouchPoint], allowed: Bool, busy: () -> Bool)
    -> Event?
  {
    guard var current = slide else { return nil }
    let touch = touching[0]
    guard allowed, touching.count == 1, touch.id == current.id,
      current.edge.keeps(x: touch.x, y: touch.y)
    else {
      slide = nil
      return current.recognized ? .slideEnded(current.edge, commit: false) : nil
    }
    let (along, across) = current.edge.distance(from: current.start, to: (touch.x, touch.y))
    if !current.recognized {
      if abs(across) > Self.slideAbort, abs(across) > abs(along) {
        slide = nil
        return nil
      }
      guard abs(along) >= min(Self.slideStart, current.step), abs(along) > abs(across) else {
        return nil
      }
      // 按下去拖着沿边走（选字、拖窗口）不是滑动：候选作废（E9）
      guard !busy() else {
        slide = nil
        return nil
      }
      current.recognized = true
      // 认成滑动的这一下不再是轻点、角落（他的 pressEligible = false）
      still = false
    }
    let steps = Int((along - current.emitted) / current.step)
    current.emitted += Double(steps) * current.step
    slide = current
    return steps == 0 ? nil : .slide(current.edge, steps: steps)
  }
}

/// 同一种轻点连着两下（他的 TapSequence；按设备和手指数 / 哪个角分开）。主线程上跑，时间是主线程收到那一下的时刻
nonisolated struct TapSequence {
  struct Key: Hashable, Sendable {
    let device: UInt
    let source: TrackpadGesture.Source
  }

  struct Pending: Equatable, Sendable {
    let key: Key
    let deadline: Double
  }

  static let interval = 0.29
  private var pending: [Key: Pending] = [:]

  /// 一下轻点：上一下还在等、没过期 = 凑成双击（nil）；否则这一下开始等第二下
  mutating func tap(_ key: Key, at time: Double) -> Pending? {
    if let prior = pending[key], time <= prior.deadline {
      pending[key] = nil
      return nil
    }
    let single = Pending(key: key, deadline: time + Self.interval)
    pending[key] = single
    return single
  }

  /// 等够了：这一下还没凑成双击（也没被后来的一下顶掉）就拿走，当轻点
  mutating func takeSingle(_ expected: Pending) -> Bool {
    guard pending[expected.key] == expected else { return false }
    pending[expected.key] = nil
    return true
  }

  /// 这一种在等的那一下作废（角落的一下让给了系统的点按）
  mutating func cancel(_ key: Key) { pending[key] = nil }
}
