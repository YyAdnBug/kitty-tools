// 听一条分布式通知（锁屏 / 解锁、辅助功能授权名单变了这类别的进程发的），注册成 deliverImmediately。
// 本 App 几乎从不在前台：AppKit 在 App 不活跃时暂停分布式通知的送达，默认的（闭包版 addObserver 就是默认的）会被系统攒着、
// 等下次激活才一起到（Apple 文档 DistributedNotificationCenter.suspended；PLAN §10 正在播放实测过）。闭包版没有
// suspensionBehavior 参数，所以要一个 NSObject 收 selector。持有它就一直在听，放掉（或 cancel）就不听了。

import Foundation

final class DistributedObserver: NSObject {
  private let handle: () -> Void

  init(_ name: Notification.Name, handle: @escaping () -> Void) {
    self.handle = handle
    super.init()
    DistributedNotificationCenter.default().addObserver(
      self, selector: #selector(fire), name: name, object: nil,
      suspensionBehavior: .deliverImmediately)
  }

  func cancel() { DistributedNotificationCenter.default().removeObserver(self) }

  deinit { DistributedNotificationCenter.default().removeObserver(self) }

  @objc private func fire() { handle() }
}
