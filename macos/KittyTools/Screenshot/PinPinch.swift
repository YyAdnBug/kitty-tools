// 钉图的触控板捏合（2026-12-12 用户拍板「认触控板的手指」）：Kitty 不在前台时，系统只把捏合手势发给前台 App——
// 钉图当不当 key、全局监听带不带辅助功能授权都收不到（三个探针实测；滚轮照常送到指针下面的窗口，所以鼠标一直好使）。
// 所以指针停在钉图上时另订一份 `Shell/Touchpad` 的触点（同启动台的捏合），自己认两指张合、按手指间距缩放那张钉图。
// 识别器是纯的（单测喂帧）；框架线程上只在 Mutex 里攒倍数，攒着的时候只投一次回主线程（框架约 8 ms 一帧，主线程来取时
// 一次拿走攒下的）——**框架线程上不碰主线程状态**（mac-native §3）。
// Kitty 在前台、钉图收得到系统的捏合（`magnify(with:)`）时听系统的：钉图记下那一刻，0.3 s 内这里攒的扔掉，不会一下缩两次。
// 系统照样把这一下捏合发给前台 App（指针不在它的窗口上，一般不理；HANDTEST 看）。
// ponytail: 只认正好两根手指；归一化坐标没按触控板的宽高比校正，竖着捏比横着捏灵一点。真机上误判多再加「两指往相反方向走」这类条件

import Foundation
import Synchronization

/// 两指张合的识别器（纯的）：喂一帧，交回这一帧钉图该乘的倍数；没在捏 = nil。
/// 开始捏要两条都满足（同启动台的捏合，`PinchRecognizer`）：间距比落指时变了 4% 以上（两指一起滑时间距也会抖几个百分点）、
/// 间距的变化不小于两指中点挪的距离（捏合是往里收 / 往外张，两指滑动是整体平移）。开始那一帧交回落指以来的全部变化，之后逐帧跟
nonisolated struct PinPinchRecognizer: Sendable {
  static let begin = log(1.04)

  /// 这一下的两根手指（按编号排好）；换了手指、不是两根就从头认
  private var fingers: [Int32] = []
  private var startDistance = 0.0
  private var startCenter = (x: 0.0, y: 0.0)
  /// 开始捏之后上一帧的间距；nil = 还没开始
  private var lastDistance: Double?

  mutating func feed(_ frame: TouchFrame) -> Double? {
    let touching = frame.touches.filter { $0.state == 3 || $0.state == 4 }
    guard touching.count == 2 else {
      self = PinPinchRecognizer()
      return nil
    }
    let (a, b) = (touching[0], touching[1])
    let distance = hypot(a.x - b.x, a.y - b.y)
    let center = (x: (a.x + b.x) / 2, y: (a.y + b.y) / 2)
    let fingers = touching.map(\.id).sorted()
    // 两指几乎叠在一起：间距的比例没意义
    guard distance > 0.01 else { return nil }
    guard fingers == self.fingers else {
      self.fingers = fingers
      startDistance = distance
      startCenter = center
      lastDistance = nil
      return nil
    }
    if let lastDistance {
      self.lastDistance = distance
      return distance / lastDistance
    }
    let travel = hypot(center.x - startCenter.x, center.y - startCenter.y)
    guard abs(log(distance / startDistance)) >= Self.begin,
      abs(distance - startDistance) >= travel
    else { return nil }
    lastDistance = distance
    return distance / startDistance
  }
}

/// 框架线程上的那一半：每个设备一个识别器、攒着的倍数（Mutex）。**必须 `nonisolated`**：工程默认 MainActor 隔离，
/// 不写的话框架线程一调进来就被 Swift 6 的隔离检查当场 trap（同 PinchTracker，G1）
nonisolated final class PinPinchTracker: Sendable {
  private struct State {
    var recognizers: [UInt: PinPinchRecognizer] = [:]
    /// 主线程还没取走的倍数（连乘）
    var factor = 1.0
    /// 已经投过一次回主线程、还没取：再来的帧只攒不投
    var posted = false
  }

  private let state = Mutex(State())
  private let post: @Sendable () -> Void

  init(post: @escaping @Sendable () -> Void) { self.post = post }

  func feed(device: UInt, frame: TouchFrame) {
    let posts = state.withLock { state -> Bool in
      var recognizer = state.recognizers[device] ?? PinPinchRecognizer()
      let factor = recognizer.feed(frame)
      state.recognizers[device] = recognizer
      guard let factor else { return false }
      state.factor *= factor
      defer { state.posted = true }
      return !state.posted
    }
    if posts { post() }
  }

  /// 主线程取走攒下的倍数
  func take() -> Double {
    state.withLock { state in
      defer {
        state.factor = 1
        state.posted = false
      }
      return state.factor
    }
  }

  /// 重新枚举过设备（醒来、插拔）：做到一半的都作废
  func reset() { state.withLock { $0 = State() } }
}

/// 订触点的那一份（PinBoard 拿着，全部钉图共用）：指针进了哪张钉图就跟哪张，离开就退订（不在钉图上时不收触控板的帧）
@MainActor
final class PinPinch {
  static let key = "pin.pinch"

  private var tracker: PinPinchTracker?
  /// 正停着的那张钉图和它的缩放
  private var owner: ObjectIdentifier?
  private var onZoom: ((Double) -> Void)?

  /// 指针进了一张钉图：之后认出的捏合交给 zoom（主线程）
  func hover(_ pin: AnyObject, zoom: @escaping (Double) -> Void) {
    owner = ObjectIdentifier(pin)
    onZoom = zoom
    guard tracker == nil else { return }
    let tracker = PinPinchTracker(post: Self.poster(to: self))
    self.tracker = tracker
    Touchpad.shared.subscribe(
      Self.key, consumer: Self.consumer(feeding: tracker),
      onReset: { [weak self] in self?.tracker?.reset() })
  }

  /// 指针离开、钉图关掉：只认现在跟着的那张（先进了下一张、后收到上一张的离开时不退订）
  func leave(_ pin: AnyObject) {
    guard owner == ObjectIdentifier(pin) else { return }
    owner = nil
    onZoom = nil
    guard tracker != nil else { return }
    tracker = nil
    Touchpad.shared.unsubscribe(Self.key)
  }

  private func flush() {
    guard let factor = tracker?.take(), factor.isFinite, factor > 0, factor != 1 else { return }
    onZoom?(factor)
  }

  /// 框架线程上收帧的那一下：在 nonisolated 的上下文里建，闭包不会被推成 MainActor（G1）
  nonisolated static func consumer(feeding tracker: PinPinchTracker) -> TouchConsumer {
    { device, frame in tracker.feed(device: device, frame: frame) }
  }

  /// 攒到倍数时投回主线程的那一下：同上，在 nonisolated 的上下文里建
  nonisolated private static func poster(to pinch: PinPinch) -> @Sendable () -> Void {
    { [weak pinch] in Task { @MainActor in pinch?.flush() } }
  }
}
