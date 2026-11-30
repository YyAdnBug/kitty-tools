// 触控板手势的真机探针（issue #59 第 3 批，按需）：默认跳过，命令行 `TEST_RUNNER_KITTY_LIVE_GESTURES=<目录>` 才跑
// （测试进程里读到的是 KITTY_LIVE_GESTURES，G16）。**会真的订 Touchpad、读这台 Mac 的触控板约 60 秒，跑之前先问用户、要他在场**；
// 只听不拦：不建事件拦截、不发合成输入，鼠标按下 / 抬起只用全局监听看（看不到、也改不了别的 App 收到的事件）。
// 它自己转事件循环（不然一帧都收不到），这一分钟里测试宿主（= Dev 版）的启动活也跟着跑：每日备份、「新」标记的起始时刻
// （Dev 版偏好里的 whatsNewStarted）会照常写，同打开一次 Dev 版（2026-11-28 实测）；全量单测不写。
// 记三样，写进 <目录>/report.md：
// - 插件的识别器认出的每一下（三到五指的轻点、长按，四个角的单指轻点 `corner(...)`，四条边的滑动 `slide(边, steps: n)` /
//   `slideEnded(边, commit:)`——四条边按各自动作的默认每步距离开着（左右 0.055、上 0.12 切换 App、下 0.02 快进快退），只记、不发键、
//   不弹切换 App 的面板、不钉指针（不传钉指针的共享状态，指针照常跟着手指走）；下边照插件的规矩只在前台是浏览器、视频播放器时开、
//   滑到一半换了 App 就停（commit false），前台每换一次记一行 `front <bundle id> seeks 0/1`；双击是主线程上两下轻点凑的，看时间就知道；
//   角落的那一下让不让给点按是主线程上看鼠标按下定的，对着下面鼠标那几行看）；
// - 单指在四个角（各 9%，同 Trackpad Edges）落下、抬起的时刻和挪了多远——拍板 B2「角落」要的数；
// - 系统发给别的 App 的鼠标按下 / 抬起：时刻、压力、阶段、连点数——看「轻点来点按」造出来的那次点按和真按下去的能不能分开。
// 跑的时候照报告开头那张单子做一遍（三到五指各轻点、双击、长按，四指捏合、三指横扫，左下角轻点、双击、按下去点一下）。

import AppKit
import Synchronization
import Testing

@testable import KittyTools

@MainActor
struct TrackpadGesturesLiveTests {
  static let steps = [
    "三指、四指、五指各轻点一下、双击一下、按住一秒", "四指捏合一下、三指左右扫一下（都不该认成轻点）",
    "四个角各用一根手指在最角上轻点一下、再双击", "左下角往里一指宽的地方轻点、双击（开着轻点来点按时系统会点一下，手势让开）",
    "左下角、右下角各真按下去点一下、再连点两下（只点按，手势不算）", "两手搭在触控板边上打几个字（不该认成长按）",
    "一根手指从左边、右边、上边、下边各落下、顺着边慢慢滑一段再抬起（记下滑了几步；不会真的调亮度音量、指针照常动）",
    "从左边往中间横着挪指针、从右边斜着往里挪（不该认成滑动）；滑着时落下第二根手指、滑出边（该停、不算数）",
    "在浏览器或视频播放器里顺着下边滑一段、在访达里也滑一段（只有前者认成滑动）；在浏览器里滑着时按 ⌘Tab 换到别的 App（该停、不算数）",
  ]

  @Test(.enabled(if: ProcessInfo.processInfo.environment["KITTY_LIVE_GESTURES"] != nil))
  func recordGestures() async throws {
    let directory = try #require(ProcessInfo.processInfo.environment["KITTY_LIVE_GESTURES"])
    let log = ProbeLog()
    let start = ProcessInfo.processInfo.systemUptime
    let tracker = GestureTracker(
      taps: [3, 4, 5], holds: [3, 4, 5], corners: Set(FingerGesture.Corner.allCases),
      edges: [.left: 0.055, .right: 0.055, .top: 0.12, .bottom: 0.02], seekEdges: [.bottom],
      onEvent: Self.events(into: log))
    tracker.setFront(TrackpadGestures.front(NSWorkspace.shared.frontmostApplication))
    let activations = NSWorkspace.shared.notificationCenter.addObserver(
      forName: NSWorkspace.didActivateApplicationNotification, object: nil, queue: .main
    ) { note in
      let app = note.userInfo?[NSWorkspace.applicationUserInfoKey] as? NSRunningApplication
      let (pid, bundle) = (app?.processIdentifier ?? 0, app?.bundleIdentifier)
      MainActor.assumeIsolated {
        let seeks = EdgeEffect.seeks(bundle)
        tracker.setFront(.init(pid: pid, seeks: seeks))
        log.add(
          String(
            format: "%.3f front %@ seeks %d", ProcessInfo.processInfo.systemUptime, bundle ?? "-",
            seeks ? 1 : 0))
      }
    }
    defer { NSWorkspace.shared.notificationCenter.removeObserver(activations) }
    Touchpad.shared.subscribe(
      "probe.gestures", consumer: Self.consumer(tracker: tracker, log: log), onReset: {})
    defer { Touchpad.shared.unsubscribe("probe.gestures") }
    let monitor = NSEvent.addGlobalMonitorForEvents(
      matching: [.leftMouseDown, .leftMouseUp, .rightMouseDown, .rightMouseUp]
    ) { event in
      // 只读 CGEvent 的字段（NSEvent 的 stage 这类只对压力事件有效）
      let cg = event.cgEvent
      log.add(
        String(
          format: "%.3f mouse %@ pressure %.2f clicks %lld subtype %lld", event.timestamp,
          "\(event.type)", cg?.getDoubleValueField(.mouseEventPressure) ?? -1,
          cg?.getIntegerValueField(.mouseEventClickState) ?? -1,
          cg?.getIntegerValueField(.mouseEventSubtype) ?? -1))
    }
    defer { monitor.map(NSEvent.removeMonitor) }
    print("gesture-probe 开始，60 秒，照 report.md 开头的单子做；availability \(Touchpad.shared.availability)")
    // 自己转事件循环，不用 Task.sleep：测试宿主里 await 时主线程不处理窗口服务器的事件，全局监听一条都收不到
    // （2026-11-28 第一次实录 0 行）。开始、结束各响一声，跑的人知道哪一分钟在记；每 5 秒记一次收到的帧数
    NSSound.beep()
    let deadline = Date(timeIntervalSinceNow: 60)
    var nextCount = Date(timeIntervalSinceNow: 5)
    while Date() < deadline {
      if let event = NSApp.nextEvent(
        matching: .any, until: Date(timeIntervalSinceNow: 0.05), inMode: .default, dequeue: true)
      {
        NSApp.sendEvent(event)
      }
      if Date() >= nextCount {
        log.add(
          String(
            format: "%.3f frames so far %d", ProcessInfo.processInfo.systemUptime,
            Touchpad.framesSeen))
        nextCount = Date(timeIntervalSinceNow: 5)
      }
    }
    NSSound.beep()
    var lines = ["# 触控板手势探针 \(Date())", "", "要做的："] + Self.steps.map { "- \($0)" }
    lines += [
      "",
      "availability: \(Touchpad.shared.availability)，帧数 \(Touchpad.framesSeen)，开始于 uptime \(start)",
      "", "```",
    ]
    lines += log.lines + ["```"]
    let url = URL(fileURLWithPath: directory).appendingPathComponent("report.md")
    try FileManager.default.createDirectory(
      at: url.deletingLastPathComponent(), withIntermediateDirectories: true)
    try lines.joined(separator: "\n").write(to: url, atomically: true, encoding: .utf8)
    print("gesture-probe 写好了 \(url.path)，\(log.lines.count) 行")
    #expect(Touchpad.shared.availability == .available)
  }

  /// 收帧：交给插件的识别器，另外看单指在角落的落下 / 抬起（在框架线程上跑，G1：闭包在 nonisolated 的静态函数里建）
  nonisolated static func consumer(tracker: GestureTracker, log: ProbeLog) -> TouchConsumer {
    let corners = CornerDowns()
    return { device, frame in
      tracker.feed(device: device, frame: frame)
      let touching = frame.touches.filter { $0.state == 3 || $0.state == 4 }
      corners.table.withLock { table in
        if touching.count == 1, let touch = touching.first {
          if var down = table[device] {
            down.far = max(down.far, hypot(touch.x - down.x, touch.y - down.y))
            table[device] = down
          } else if (touch.x <= 0.09 || touch.x >= 0.91) && (touch.y <= 0.09 || touch.y >= 0.91) {
            table[device] = (touch.x, touch.y, frame.time, 0)
            log.add(String(format: "%.3f corner down x %.3f y %.3f", frame.time, touch.x, touch.y))
          }
        } else if let down = table.removeValue(forKey: device) {
          log.add(
            String(
              format: "%.3f corner up after %.3f s, moved %.3f, fingers now %d", frame.time,
              frame.time - down.time, down.far, touching.count))
        }
      }
    }
  }

  nonisolated static func events(into log: ProbeLog)
    -> @Sendable (
      UInt, FingerGesture.Event, Double
    ) -> Void
  {
    { device, event, time in
      log.add(
        String(
          format: "%.3f gesture %@ device %lu (uptime %.3f)", time, "\(event)", device,
          ProcessInfo.processInfo.systemUptime))
    }
  }
}

/// 单指在角落落下的那一下（Mutex 不能被逃逸闭包直接捕获，包一层）
nonisolated final class CornerDowns: Sendable {
  let table = Mutex<[UInt: (x: Double, y: Double, time: Double, far: Double)]>([:])
}

/// 几条线程上一起记（框架线程、主线程）
nonisolated final class ProbeLog: Sendable {
  private let storage = Mutex<[String]>([])
  var lines: [String] { storage.withLock { $0 } }
  func add(_ line: String) { storage.withLock { $0.append(line) } }
}
