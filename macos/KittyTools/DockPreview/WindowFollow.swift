// 切到别的桌面上的窗口时跟过去（2026-12-28，用户反馈「切换窗口在别的桌面的好像无法跳过去」；程序坞预览、窗口切换器、启动器搜窗口
// 共用，DockWindows.focus 切完就调）。
// 为什么光「App 到前台 + 这扇当 key」（WindowServer.bringToFront）不够，27.3 上读系统代码认出来的：
// - App 被激活时先看当前桌面有没有自己的窗口，有就用那扇、不切桌面；一扇都没有时，才看 系统设置 › 桌面与程序坞 里「切换到某个应用程序时，
//   会切换到……空间」开没开；App 本来就在前台时连激活都没有；
// - 按窗口切桌面靠的是「前台 App 把那扇窗口排到最前」，窗口服务器这时一定跟着切，不看上面那项设置。「当 key」那条事件只给焦点、不排序。
// 所以要再让它排到最前。别的桌面上的窗口不在 App 报的窗口列表里，拿不到辅助功能对象；但 App 报「焦点窗口」「主窗口」时不按桌面滤，
// 那扇当上 key 就从这里拿到、按 AXRaise。本 App 自己的窗口直接 makeKeyAndOrderFront。
// 那扇已经在屏上（绝大多数）时什么都不做；没到的每 0.1 秒看一眼，1.5 秒还没到记一行日志、说一声。
// 真切不过去的一种：有人用终端命令关掉了程序坞的自动切桌面（workspaces-auto-swoosh），切桌面最后由程序坞做，它关了谁都切不动。
// ponytail: 只认「到没到屏上」；macOS 26 上有人报切过去后那扇没当上 key（AltTab #5985，27 上复现不出），真有人报再补一次「当 key」。
// App 卡住不回话时，这 1.5 秒里每一下最多占主线程 0.2 秒（两句各 0.1 秒）。

import AppKit
import ApplicationServices

@MainActor enum WindowFollow {
  /// 这一刻看到的样子
  struct Look: Equatable {
    /// 那扇在屏上（哪块屏的当前桌面都算；切换动画一开始就算）
    var onScreen = false
    /// 它的 App 在前台
    var inFront = false
    /// App 报的焦点窗口 / 主窗口就是它
    var isKey = false
  }

  enum Step: Equatable {
    /// 到了
    case arrived
    /// 用户又去了别的 App：不再管
    case left
    /// 排到最前（切桌面靠它）
    case raise
    /// 还没当上 key：再「到前台 + 当 key」一次
    case again
    case wait
    /// 等够了还没到
    case stuck
  }

  enum Cause: Equatable { case dockCommand, setting, unknown }

  static let interval: Duration = .milliseconds(100)
  /// 排过一次、隔这么多下还没到，再排一次
  static let raiseEvery = 5
  static let againAt = 6
  static let lastTick = 15

  /// 第 tick 下该做什么。纯函数，配单测。wasInFront：它的 App 这一趟里到过前台；raisedAt：上次排到最前是第几下
  static func step(tick: Int, look: Look, wasInFront: Bool, raisedAt: Int?) -> Step {
    if look.onScreen { return .arrived }
    if wasInFront, !look.inFront { return .left }
    if tick >= lastTick { return .stuck }
    if look.inFront, look.isKey, raisedAt.map({ tick - $0 >= raiseEvery }) ?? true {
      return .raise
    }
    return raisedAt == nil && tick == againAt ? .again : .wait
  }

  /// 切不过去是因为什么（两个都是系统的偏好，没存过 = 开着）。纯函数，配单测
  static func cause(autoSwoosh: Bool?, switchesOnActivate: Bool?) -> Cause {
    if autoSwoosh == false { return .dockCommand }
    return switchesOnActivate == false ? .setting : .unknown
  }

  /// 切不过去时说一声用（AppDelegate 建窗口切换器时接上；单测里是 nil）
  static weak var island: Island?

  private static var following: Task<Void, Never>?
  /// 说过一次就不再说（之后只响一声）
  private static var told = false

  /// 刚切完这扇：不在屏上就跟着，直到它到了。own：是本 App 自己的窗口时给它
  static func start(_ id: CGWindowID, of pid: pid_t, own: NSWindow?) {
    following?.cancel()
    following = nil
    guard !DockWindows.isOnScreen(id) else { return }
    following = Task {
      var wasInFront = false
      var raisedAt: Int?
      for tick in 0...lastTick {
        let front = NSWorkspace.shared.frontmostApplication?.processIdentifier == pid
        // 别的 App 的那扇当上 key 才拿得到；本 App 的不问辅助功能（主线程问自己要等到超时）
        let element = front && own == nil ? keyWindow(id, of: pid) : nil
        let look = Look(
          onScreen: DockWindows.isOnScreen(id), inFront: front, isKey: own != nil || element != nil)
        switch step(tick: tick, look: look, wasInFront: wasInFront, raisedAt: raisedAt) {
        case .arrived:
          Log.dockPreview.info("窗口 #\(id) 原来不在屏上，第 \(tick) 下到了（排到最前：\(raisedAt ?? -1)）")
          return
        case .left:
          Log.dockPreview.info("窗口 #\(id) 还没到屏上，前台换成了别的 App，不跟了")
          return
        case .raise:
          raisedAt = tick
          if let own {
            own.makeKeyAndOrderFront(nil)
          } else if let element {
            AXUIElementPerformAction(element, kAXRaiseAction as CFString)
          }
        case .again: _ = WindowServer.bringToFront(pid: pid, window: id)
        case .wait: break
        case .stuck: return failed(id, look: look, raisedAt: raisedAt)
        }
        wasInFront = wasInFront || front
        guard (try? await Task.sleep(for: interval)) != nil else { return }
      }
    }
  }

  /// App 报的焦点窗口或主窗口是这扇就给它的辅助功能对象
  private static func keyWindow(_ id: CGWindowID, of pid: pid_t) -> AXUIElement? {
    let app = AXUIElementCreateApplication(pid)
    return [kAXFocusedWindowAttribute, kAXMainWindowAttribute].firstNonNil { attribute in
      guard let value = DockWatcher.value(app, attribute, timeout: WindowRecency.focusTimeout),
        CFGetTypeID(value) == AXUIElementGetTypeID()
      else { return nil }
      let window = value as! AXUIElement
      AXUIElementSetMessagingTimeout(window, WindowRecency.focusTimeout)
      return WindowServer.windowID(of: window) == id ? window : nil
    }
  }

  private static func failed(_ id: CGWindowID, look: Look, raisedAt: Int?) {
    let place = WindowServer.place(of: id)
    let cause = cause(
      autoSwoosh: UserDefaults(suiteName: "com.apple.dock")?.object(
        forKey: "workspaces-auto-swoosh")
        as? Bool,
      switchesOnActivate: UserDefaults.standard.object(forKey: "AppleSpacesSwitchOnActivate")
        as? Bool)
    Log.dockPreview.error(
      "没切到窗口 #\(id)：place \(place.map { "\($0)" } ?? "?")，inFront \(look.inFront)，isKey \(look.isKey)，raisedAt \(raisedAt ?? -1)，cause \(cause)"
    )
    // 半路关掉了的、哪个桌面都不在的：没有桌面可切
    guard place == .other else { return }
    guard cause != .unknown, !told else { return NSSound.beep() }
    told = true
    if cause == .dockCommand {
      island?.show(
        "切不到那扇窗口所在的桌面", detail: "程序坞的自动切换桌面被终端命令关掉了，拷贝命令恢复它", tone: .warning,
        actions: [
          Island.Action("拷贝命令") {
            Paster.write(string: restoreCommand)
            island?.show("已拷贝命令", detail: "粘贴到「终端」里运行，程序坞会重启一下")
          }
        ])
    } else {
      island?.show(
        "切不到那扇窗口所在的桌面", detail: "在 桌面与程序坞 › 调度中心 里打开「切换到某个应用程序时…」那一项再试", tone: .warning,
        actions: [
          Island.Action("打开系统设置", opens: true) {
            if let url = URL(
              string: "x-apple.systempreferences:com.apple.Desktop-Settings.extension")
            {
              NSWorkspace.shared.open(url)
            }
          }
        ])
    }
  }

  /// 只给用户拷去终端里自己运行：删掉那条设置（回到系统默认的开）、重启程序坞
  static let restoreCommand =
    "defaults delete com.apple.dock workspaces-auto-swoosh; killall Dock"
}
