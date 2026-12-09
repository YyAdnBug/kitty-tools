// 慢启动的 App 抢走面板键盘时拿不拿回来（LaunchSteal，2026-12-08 面板焦点）：只测纯函数，不建面板、不起 App。
// 时刻都按「第 95 秒呼出、第 100 秒丢 key」摆

import Foundation
import Testing

@testable import KittyTools

@MainActor
struct LaunchStealTests {
  /// 你报的那一下：呼出前点开、还没启动完就激活，呼出以后只在面板里打过字、点过
  private func signals(
    launchedBeforeOpen: Bool = true, finishedLaunching: Bool = false,
    finishedAt: TimeInterval? = nil, hidKey: TimeInterval = 99.5, ownKey: TimeInterval = 99.5,
    hidClick: TimeInterval = 97, ownClick: TimeInterval = 97, spaceChanged: TimeInterval = 50,
    taken: Int = 0
  ) -> LaunchSteal.Signals {
    LaunchSteal.Signals(
      summonedAt: 95, lostAt: 100, launchedBeforeOpen: launchedBeforeOpen,
      finishedLaunching: finishedLaunching, finishedAt: finishedAt, hidKey: hidKey,
      ownKey: ownKey, hidClick: hidClick, ownClick: ownClick, spaceChanged: spaceChanged,
      taken: taken)
  }

  @Test func takesBackFromAppStillLaunching() {
    #expect(LaunchSteal.steals(signals()))
  }

  @Test func onlyAppsLaunchedBeforeThePanel() {
    // 面板里打开的（启动晚于呼出）是你要去的地方
    #expect(!LaunchSteal.steals(signals(launchedBeforeOpen: false)))
  }

  @Test func onlyDuringTheLaunch() {
    // 启动完不到 2 秒的那一下（启动完再自己激活一次的 App）算，更晚的、没看到启动完的（早就开着的）不算
    #expect(LaunchSteal.steals(signals(finishedLaunching: true, finishedAt: 99)))
    #expect(LaunchSteal.steals(signals(finishedLaunching: true, finishedAt: 100.07)))
    #expect(!LaunchSteal.steals(signals(finishedLaunching: true, finishedAt: 97)))
    #expect(!LaunchSteal.steals(signals(finishedLaunching: true, finishedAt: nil)))
  }

  @Test func keyThatWentElsewhereIsYours() {
    // ⌘Tab 的 Tab、别的 App 的快捷键：硬件来的键比本 App 收到的新，呼出以后多久以前都算（按住切换器挑了好一会儿）
    #expect(!LaunchSteal.steals(signals(hidKey: 99.8, ownKey: 99.2)))
    #expect(!LaunchSteal.steals(signals(hidKey: 96, ownKey: 95)))
    // 呼出之前按的（呼出时本 App 收到的那次记成呼出那一刻）不算
    #expect(LaunchSteal.steals(signals(hidKey: 94.9, ownKey: 95)))
    // 正打着字被抢：丢 key 前 30 ms 内落进慢 App 的那一下不算你转去别处
    #expect(LaunchSteal.steals(signals(hidKey: 99.99, ownKey: 99.9)))
  }

  @Test func clickElsewhereIsYours() {
    // 呼出以后点了别处（含程序坞上再点一下还在弹的它），多久以前都算
    #expect(!LaunchSteal.steals(signals(hidClick: 99.7, ownClick: 95)))
    #expect(!LaunchSteal.steals(signals(hidClick: 96, ownClick: 95)))
    // 点击没有按键那 30 ms 的宽限：点进慢 App 的窗口、它马上拿走键盘，是你要去那里
    #expect(LaunchSteal.userActed(signals(hidClick: 99.995, ownClick: 95)))
    // 点在本 App 自己的面板里
    #expect(LaunchSteal.steals(signals(hidClick: 99.7, ownClick: 99.7)))
  }

  @Test func spaceSwitchIsYours() {
    #expect(!LaunchSteal.steals(signals(spaceChanged: 99.6)))
    // 呼出之前切的、丢 key 之后才切的（它自己的窗口在别的桌面）不算
    #expect(LaunchSteal.steals(signals(spaceChanged: 94)))
    #expect(LaunchSteal.steals(signals(spaceChanged: 100.02)))
  }

  @Test func atMostThreeTimesPerApp() {
    #expect(LaunchSteal.steals(signals(taken: 2)))
    #expect(!LaunchSteal.steals(signals(taken: 3)))
  }

  /// 等原 App 回到前台的那一会儿（丢 key 在第 100 秒）：点了别处、切了桌面就不拿了，打字不算
  @Test func waitingForTheOriginalApp() {
    #expect(!LaunchSteal.actedSince(100, hidClick: 99, ownClick: 95, spaceChanged: 50))
    #expect(LaunchSteal.actedSince(100, hidClick: 100.02, ownClick: 95, spaceChanged: 50))
    // 点的是本 App 自己的面板
    #expect(!LaunchSteal.actedSince(100, hidClick: 100.2, ownClick: 100.2, spaceChanged: 50))
    #expect(LaunchSteal.actedSince(100, hidClick: 99, ownClick: 95, spaceChanged: 100.3))
  }
}
