// 边缘滑动的指针拦截。只模拟通知和端口状态，不注册事件拦截、不读取输入。
import Testing

@testable import KittyTools

struct EdgePointerDisableTests {
  @Test func alreadyDisabled() {
    var armed = true
    let close = EdgePointer.shouldDisablePin(armed: &armed, enabled: false)
    #expect(!close)
    #expect(!armed)
  }

  @Test func repeatedNotificationsSkipPort() {
    var armed = false
    var checks = 0
    func enabled() -> Bool {
      checks += 1
      return true
    }
    for _ in 0..<10_000 {
      if EdgePointer.shouldDisablePin(armed: &armed, enabled: enabled()) {
        Issue.record("重复停用会引发下一条通知")
        break
      }
    }
    #expect(checks == 0)
    #expect(!armed)
  }

  @Test func lateNotificationAfterRearming() {
    var armed = false
    for _ in 0..<5 {
      armed = true
      let close = EdgePointer.shouldDisablePin(armed: &armed, enabled: true)
      #expect(close)
      #expect(!armed)
      let again = EdgePointer.shouldDisablePin(armed: &armed, enabled: true)
      #expect(!again)
    }
  }
}
