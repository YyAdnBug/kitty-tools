// 屏幕醒没醒着（2026-12-09 设置焕新 B6）：锁屏、显示器熄了、切到别的用户时 isAwake 是 false。一直在转的动画、每秒刷新的计时
// 看它停下来——锁着、熄着没人看，别白转（刘海岛耳朵上的倒数和跳动条、菜单栏那一项的倒数、录音条的电平）。只管画面：录音、
// 长截图、提醒到点这些活照旧（停不停各有各的规矩）。启动时建好（AppDelegate），不然头一回用到时正锁着就认成醒着
import AppKit

@Observable final class ScreenWake {
  static let shared = ScreenWake()
  /// isAwake 变了（AppKit 那边自己管图层动画的用：提醒光圈、全屏提醒的表情、录制红点）
  static let changed = Notification.Name("KittyScreenWakeChanged")

  private(set) var isAwake = true

  @ObservationIgnored private var locked = false
  @ObservationIgnored private var asleep = false
  @ObservationIgnored private var away = false
  @ObservationIgnored private var observers: [DistributedObserver] = []

  private init() {
    // 锁屏是分布式通知，要立即送达（同 AppDelegate 的 lockObserver）
    observers = [
      DistributedObserver(.init("com.apple.screenIsLocked")) { [weak self] in
        self?.locked = true
        self?.update()
      },
      DistributedObserver(.init("com.apple.screenIsUnlocked")) { [weak self] in
        self?.locked = false
        self?.update()
      },
    ]
    let center = NSWorkspace.shared.notificationCenter
    for (name, asleep, away) in [
      (NSWorkspace.screensDidSleepNotification, true as Bool?, nil as Bool?),
      (NSWorkspace.screensDidWakeNotification, false, nil),
      (NSWorkspace.sessionDidResignActiveNotification, nil, true),
      (NSWorkspace.sessionDidBecomeActiveNotification, nil, false),
    ] {
      center.addObserver(forName: name, object: nil, queue: .main) { [weak self] _ in
        MainActor.assumeIsolated {
          if let asleep { self?.asleep = asleep }
          if let away { self?.away = away }
          self?.update()
        }
      }
    }
  }

  private func update() {
    let awake = !locked && !asleep && !away
    guard awake != isAwake else { return }
    isAwake = awake
    NotificationCenter.default.post(name: Self.changed, object: self)
  }
}
