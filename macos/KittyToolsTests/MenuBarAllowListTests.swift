// 菜单栏收纳的两处回归（2026-12-11，0.11.0 测试包「收起 App 后闪退、再也打不开」）：
// - 27 的白名单（MenuBarAllowList）：开的时候交给私有框架的完成回调，框架会留着、过后才调。不碰真的框架（一开就把这台 Mac 的
//   菜单栏图标藏了）：拿一个照同样签名、留着回调的假实现走 MenuBarAllowList.send。参数没写 @escaping 的话 Swift 运行时在这里
//   终止整个测试进程（「closure argument passed as @noescape to Objective-C has escaped」）。
// - 主线程外不问本 App 自己的菜单栏（MenuBarItems.appMenus）：同一个进程的辅助功能请求在调用的线程上直接由 AppKit 答。

import Foundation
import ObjectiveC
import Testing

@testable import KittyTools

struct MenuBarAllowListTests {
  /// 回调在调用返回以后才调（框架等自己的 XPC 会话连上才回话）
  @Test func completionMayOutliveTheCall() async throws {
    let fake = KeepingAssertion()
    let implementation = try #require(
      class_getMethodImplementation(
        KeepingAssertion.self, NSSelectorFromString("activateWithConfiguration:completionHandler:"))
    )
    let succeeded = await withCheckedContinuation {
      (continuation: CheckedContinuation<Bool, Never>) in
      MenuBarAllowList.send(fake, implementation: implementation, configuration: NSObject()) {
        continuation.resume(returning: $0 == nil)
      }
      fake.finish()
    }
    #expect(succeeded)
  }

  /// 前台是本 App 自己时不读它的菜单标题（交回空的，不在后台线程碰 AppKit）
  @Test func ownMenusAreNotRead() async {
    #expect(await MenuBarItems.appMenus(pid: getpid()).isEmpty)
  }

  /// Kitty 自己在前台时点菜单栏（2026-12-18）：主线程读自己的菜单标题，同一个进程当场答，不等辅助功能的超时（一个元素 0.25 s）
  @Test @MainActor func ownMenusAnswerOnTheMainThread() {
    let start = ContinuousClock.now
    let menus = MenuBarItems.ownMenus()
    print(
      "own-menus trusted=\(Permissions.isAccessibilityTrusted) count=\(menus.count) \(ContinuousClock.now - start)"
    )
    #expect(ContinuousClock.now - start < .milliseconds(200))
  }
}

/// 照 MBAssessmentModeAssertion 那个方法的签名：把回调存下来，finish 时才调
private final class KeepingAssertion: NSObject {
  private var kept: (@Sendable (NSError?) -> Void)?

  @objc(activateWithConfiguration:completionHandler:)
  func activate(configuration: AnyObject, completionHandler: @escaping @Sendable (NSError?) -> Void)
  {
    kept = completionHandler
  }

  func finish() {
    kept?(nil)
    kept = nil
  }
}
