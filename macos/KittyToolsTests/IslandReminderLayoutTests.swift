// 刘海岛跨屏，以及下拉取消时刚到的提醒。
import AppKit
import Observation
import Synchronization
import Testing

@testable import KittyTools

@MainActor struct IslandReminderLayoutTests {
  /// 复用同一扇窗口时，换屏只会改几何，不能靠悬停或下一条提示才刷新。
  @Test func movingBetweenScreensInvalidatesLayout() {
    let notch = Island.Geometry.notch(width: 189, height: 32)
    let island = Island(showing: nil, geometry: notch)
    for target in [Island.Geometry.capsule(menuBar: 25), notch] {
      let changed = Mutex(false)
      withObservationTracking {
        _ = island.geometry
      } onChange: {
        changed.withLock { $0 = true }
      }
      island.geometry = target
      let notified = changed.withLock { $0 }
      #expect(notified)
    }
  }

  /// 下拉未过半时来了提醒，松手换成它。内容和按钮不能留在原来半收起的形状里。
  @Test func cancelledOpenRevealsPinnedReminder() throws {
    guard !Style.reduceMotion else { return }
    let island = Island(showing: nil, geometry: .notch(width: 189, height: 32))
    island.shapeTarget = IslandGeometry(
      frame: CGRect(x: 197.5, y: 0, width: 205, height: 37),
      ear: 10, bottom: 13, floor: CGSize(width: 173, height: 26), contentTop: 32, capsule: false)
    island.openHeight = 237
    try #require(island.beginOpen())
    island.pull(to: 50)
    try #require(island.pull == 0.75)
    island.pin(
      "测试提醒", detail: nil, symbol: "alarm.fill", actions: [], owner: ReminderCenter.pinOwner
    ) {}
    try #require(island.isBoardOpen && island.content == nil)
    island.releasePull(speed: 0)
    #expect(island.isShowingPinned && island.content?.title == "测试提醒")
    #expect(island.isOpen && !island.isBoardOpen && !island.isPulling)
    #expect(island.pull == 0 && island.pullRest == nil)
  }
}
