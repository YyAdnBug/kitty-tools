// 边缘滑动钉指针的拦截收到「被停用」的通知（PR #124）：只有系统停的才算。只喂开着没有的状态，不建事件拦截、不读输入。
import Testing

@testable import KittyTools

struct EdgePointerDisableTests {
  /// 系统停的（回调超时）：记着开、端口却关着
  @Test func systemStopCounts() {
    #expect(EdgePointer.isSystemStop(armed: true, enabled: false))
  }

  /// 自己关上来的通知：不管来多少条都不算，也不去问端口
  @Test func ownCloseIsIgnored() {
    var checks = 0
    func enabled() -> Bool {
      checks += 1
      return false
    }
    // 写在 #expect 外面：宏会先把参数算出来，看不出问没问端口
    let stops = (0..<100).filter { _ in EdgePointer.isSystemStop(armed: false, enabled: enabled()) }
    #expect(stops.isEmpty && checks == 0)
  }

  /// 自己关上来的通知晚到、这中间又打开了：正在滑的这一段不打断
  @Test func lateNoticeAfterReopeningIsIgnored() {
    #expect(!EdgePointer.isSystemStop(armed: true, enabled: true))
  }
}
