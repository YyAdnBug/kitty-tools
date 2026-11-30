// 主界面原地展开的端口、IP 两页（Shell/HomeDetail.swift，issue #60 第 4 批）：按进程分组、按键、上膛和强制结束、面板的高。
// 不碰真的进程和剪贴板（拷贝会写系统剪贴板，这里不测）。

import AppKit
import Carbon.HIToolbox
import Foundation
import Testing

@testable import KittyTools

struct HomeDetailTests {
  private func entry(_ pid: Int32, ppid: Int32 = 1, path: String = "/usr/local/bin/node")
    -> Processes.Entry
  {
    Processes.Entry(pid: pid, memory: 1_000_000, path: path, ppid: ppid)
  }

  /// 按进程分组：一个进程一行、端口排好；父进程也在听的端口不算（只剩父进程那一行）；本 App 和它的子进程、loginwindow 不列；
  /// 程序坞里的 App 不写工作目录，根目录也不写；按最小的端口排
  @Test func listenersGroupByProcess() {
    let own = ProcessInfo.processInfo.processIdentifier
    let snapshot = Processes.PortSnapshot(
      entries: [
        entry(100), entry(101, ppid: 100), entry(200, path: "/usr/bin/python3"), entry(own),
        entry(300, ppid: own), entry(400, path: "/Applications/Docker.app/Contents/MacOS/Docker"),
        entry(500, path: Processes.unlisted.first!), entry(600),
      ],
      ports: [
        100: [8080, 3000], 101: [3000], 200: [8000], 300: [9999], 400: [5432], 500: [1], 600: [],
      ],
      directories: [100: NSHomeDirectory() + "/work/blog", 200: "/", 400: "/tmp"],
      apps: [400: .init(path: "/Applications/Docker.app", name: "Docker")])
    let rows = Processes.listeners(snapshot)
    #expect(rows.map(\.entry.pid) == [100, 400, 200])
    #expect(rows[0].ports == [3000, 8080] && rows[0].directory == "~/work/blog")
    #expect(rows[1].entry.app?.name == "Docker" && rows[1].directory == nil)
    #expect(rows[2].directory == nil)
  }

  @Test func keysAndKinds() {
    #expect(HomeDetail.key(code: kVK_UpArrow, modifiers: []) == .up)
    #expect(HomeDetail.key(code: kVK_DownArrow, modifiers: []) == .down)
    #expect(HomeDetail.key(code: kVK_Return, modifiers: []) == .copy)
    #expect(HomeDetail.key(code: kVK_Escape, modifiers: []) == .back)
    #expect(HomeDetail.key(code: kVK_LeftArrow, modifiers: []) == .back)
    #expect(HomeDetail.key(code: kVK_Delete, modifiers: .command) == .end)
    #expect(HomeDetail.key(code: kVK_Delete, modifiers: []) == nil)
    #expect(HomeDetail.key(code: kVK_ANSI_A, modifiers: []) == nil)
    #expect(HomeDetail.Kind(command: "builtin:port") == .ports)
    #expect(HomeDetail.Kind(command: "builtin:ip") == .ip)
    #expect(HomeDetail.Kind(command: "builtin:kill") == nil)
    #expect(HomeDetail.address(3000) == "localhost:3000")
    // 至少留一行的位置；多了在里面滚
    let one = HomeDetail.height(.ports, rows: 0)
    #expect(HomeDetail.height(.ports, rows: 1) == one)
    #expect(
      HomeDetail.height(.ports, rows: 50)
        == one + CGFloat(HomeDetail.maxRows - 1) * HomeDetail.portRowHeight)
  }

  /// 「结束」第一下上膛、第二下才做；结束过、过了一会儿还在的下一下是强制；不在了的退膛
  @MainActor @Test func endArmsThenEnds() {
    let model = HomeModel()
    var calls: [(Int32, Bool)] = []
    model.endProcess = { calls.append(($0.pid, $1)) }
    let node = Processes.Listener(entry: entry(100), ports: [3000], directory: nil)
    model.apply([node])
    model.end(node)
    #expect(model.armed == 100 && calls.isEmpty)
    model.end(node)
    #expect(model.armed == nil && calls.count == 1 && calls[0] == (100, false))
    // 马上刷新还在：还不算没退出
    model.apply([node])
    #expect(model.stubborn.isEmpty)
    // 过了 1.5 秒还在：换成强制
    model.apply([node], now: .now.addingTimeInterval(HomeDetail.stubbornAfter + 0.1))
    #expect(model.stubborn == [100])
    model.end(node)
    model.end(node)
    #expect(calls.count == 2 && calls[1] == (100, true))
    // 上了膛的那个不在了：退膛
    model.end(node)
    model.apply([])
    #expect(model.armed == nil && model.stubborn.isEmpty)
  }

  /// 系统服务（控制中心占着 5000）照列，但「结束」和 ⌘⌫ 都不做；/usr/bin 下的照常能结束
  @MainActor @Test func servicesCannotBeEnded() {
    let model = HomeModel()
    var calls: [Int32] = []
    model.endProcess = { entry, _ in calls.append(entry.pid) }
    let control = Processes.Listener(
      entry: entry(
        673, path: "/System/Library/CoreServices/ControlCenter.app/Contents/MacOS/ControlCenter"),
      ports: [5000, 7000], directory: nil)
    let netcat = Processes.Listener(
      entry: entry(900, path: "/usr/bin/nc"), ports: [1234], directory: nil)
    #expect(control.entry.isService && control.entry.isSystem)
    #expect(!netcat.entry.isService && netcat.entry.isSystem)
    #expect(entry(1, path: "/usr/libexec/rapportd").isService)
    model.apply([control, netcat])
    model.end(control)
    model.end(control)
    #expect(model.armed == nil && calls.isEmpty)
    model.end(netcat)
    model.end(netcat)
    #expect(calls == [900])
  }

  /// ↑↓ 在行里走、夹在头尾；刷新后行少了，选中的夹回范围
  @MainActor @Test func selectionMoves() {
    let model = HomeModel()
    model.detail = .ports
    let rows = [100, 200, 300].map {
      Processes.Listener(entry: entry(Int32($0)), ports: [$0], directory: nil)
    }
    model.apply(rows)
    model.handleDetail(.down)
    #expect(model.detailSelection == 0)
    model.handleDetail(.down)
    model.handleDetail(.down)
    model.handleDetail(.down)
    #expect(model.detailSelection == 2)
    model.handleDetail(.up)
    #expect(model.detailSelection == 1)
    // 选中跟着进程走：前面多了一行，选中的还是 PID 200；它不在了就不选（不会落到别的进程上）
    let early = Processes.Listener(entry: entry(50), ports: [22], directory: nil)
    model.apply([early] + rows)
    #expect(model.detailSelection == 2 && model.listeners[2].entry.pid == 200)
    model.apply(Array(rows.prefix(1)))
    #expect(model.detailSelection == nil)
    #expect(model.size.height == HomeDetail.height(.ports, rows: 1))
    model.handleDetail(.back)
    #expect(model.detail == nil)
  }
}
