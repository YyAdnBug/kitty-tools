// 触控板手势第六处事件拦截的实机只读核对（按需，2026-12-13）：默认跳过，命令行 `TEST_RUNNER_KITTY_LIVE_EDGE_POINTER=1` 才跑，
// 要测试宿主（= Dev 版）有「辅助功能」授权，约 1 秒。**不发合成事件、不碰触控板、不挪指针**：真的建 EdgePointer 的两个拦截，
// 只读系统的拦截列表（CGGetEventTapList）核对——两个都平时关着（mac-overlay-panel §11），接点按的开关跟着 settleClicks 走、钉指针的
// 跟着「手指在不在边上」走，撤掉以后本进程一个都不剩。开着的那一刻没有接点按的识别器、没认出滑动，真的点击和移动原样放过。改了
// EdgePointer 的起停、开关后跑。

import CoreGraphics
import Foundation
import Synchronization
import Testing

@testable import KittyTools

@MainActor
struct EdgePointerLiveTests {
  @Test(.enabled(if: ProcessInfo.processInfo.environment["KITTY_LIVE_EDGE_POINTER"] != nil))
  func clickTapIdlesOff() async throws {
    try #require(Permissions.isAccessibilityTrusted, "测试宿主没有「辅助功能」授权")
    let before = Self.ownTaps()
    let pointer = EdgePointer()
    pointer.apply(pin: true, clicks: true)
    defer { pointer.apply(pin: false, clicks: false) }
    for _ in 0..<40 where pointer.shared.listening.load(ordering: .relaxed) == 0 {
      try await Task.sleep(for: .milliseconds(25))
    }
    try #require(pointer.shared.listening.load(ordering: .relaxed) > 0, "拦截没建起来")

    let pinMask = EdgePointer.mask(EdgePointer.pinTypes)
    let clickMask = EdgePointer.mask(EdgePointer.clickTypes)
    let added = { Self.ownTaps().filter { tap in !before.contains { $0.id == tap.id } } }
    let taps = added()
    print(
      "edge-pointer-probe 拦截 "
        + taps.map { "0x\(String($0.mask, radix: 16)) \($0.enabled ? "开" : "关")" }
        .joined(separator: "、"))
    #expect(taps.count == 2)
    #expect(taps.allSatisfy { !$0.listen })
    #expect(taps.contains { $0.mask == pinMask && !$0.enabled })
    #expect(taps.contains { $0.mask == clickMask && !$0.enabled })

    pointer.shared.settleClicks { true }
    #expect(try await Self.tap(clickMask, among: added, enabled: true))
    pointer.shared.settleClicks { false }
    #expect(try await Self.tap(clickMask, among: added, enabled: false))
    // 落在边上、还没认出是滑动：只读指针在哪、不挪
    pointer.shared.frame(device: 1, phase: .pending)
    #expect(try await Self.tap(pinMask, among: added, enabled: true))
    pointer.shared.frame(device: 1, phase: .none)
    #expect(try await Self.tap(pinMask, among: added, enabled: false))

    pointer.apply(pin: false, clicks: false)
    for _ in 0..<40 where pointer.shared.listening.load(ordering: .relaxed) > 0 {
      try await Task.sleep(for: .milliseconds(25))
    }
    #expect(added().isEmpty)
  }

  /// 收 mask 的那个拦截变成 enabled 了没有（系统的列表可能晚一点跟上，最多等半秒）
  private static func tap(
    _ mask: CGEventMask, among taps: () -> [Tap], enabled: Bool
  ) async throws -> Bool {
    for _ in 0..<20 {
      if taps().contains(where: { $0.mask == mask && $0.enabled == enabled }) { return true }
      try await Task.sleep(for: .milliseconds(25))
    }
    return false
  }

  struct Tap {
    var id: UInt32
    var listen: Bool
    var enabled: Bool
    var mask: CGEventMask
  }

  /// 本进程建的事件拦截（开着的、关着的都算），只读系统的列表
  private static func ownTaps() -> [Tap] {
    var count: UInt32 = 0
    CGGetEventTapList(0, nil, &count)
    // 多留几格：两次调用之间别处可能又建了拦截
    var list = [CGEventTapInformation](repeating: .init(), count: Int(count) + 16)
    CGGetEventTapList(UInt32(list.count), &list, &count)
    return list.prefix(Int(count))
      .filter { $0.tappingProcess == getpid() }
      .map {
        Tap(
          id: $0.eventTapID, listen: $0.options == .listenOnly, enabled: $0.enabled,
          mask: $0.eventsOfInterest)
      }
  }
}
