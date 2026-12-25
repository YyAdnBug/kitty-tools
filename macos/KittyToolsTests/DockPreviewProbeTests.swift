// 程序坞预览的本机探针（第九族第 1 批；按需开，默认跳过）：`TEST_RUNNER_KITTY_DOCK_PROBE=1` 才跑。只读、不动屏幕：
//   - 两项授权、WindowServer 的私有接口哪些不在；
//   - 程序坞的辅助功能结构（列表、各种子角色的图标各几个、App 图标带不带 AXURL）、观察者挂不挂得上；
//   - 每个开着的普通 App 列窗口要多久、各种状态各几扇，每扇在哪个桌面；
//   - 截缩略图（WindowServer 1x 截 + 缩小）每扇要多久；私有接口截出来的原图是有内容、全透明还是没截到（按窗口状态记，
//     看最小化的窗口是哪一种）；
//   - minimized()：程序坞右边最小化的窗口那几格有哪些属性、按标题配不配得回窗口、停上去程序坞报不报选中（要人在场，2026-12-09）；
//   - apps()：某几个 App（默认 Telegram、微信）的窗口在辅助功能 / 全表里原样什么样，最小化的那一格最后挑中哪一扇（不用人停鼠标）。
// 不切窗口、不关窗口、不挪鼠标（停到图标上发不发通知要真机手测）。数字打进日志，grep「dock-probe」看；测试宿主是 Dev 版，
// 它有没有辅助功能 / 屏幕录制授权就决定能量到什么。

import AppKit
import Testing

@testable import KittyTools

@MainActor
struct DockPreviewProbeTests {
  nonisolated private static var isEnabled: Bool {
    ProcessInfo.processInfo.environment["KITTY_DOCK_PROBE"] == "1"
  }

  private func say(_ line: String) { print("dock-probe \(line)") }

  /// ⌘Tab 切换器读不读得到（2026-11-06 拍板 C；同日用户报 27 上没生效）：要人在场——开跑后三分钟内按住 ⌘ 按几下 Tab、
  /// 停在切换器上一两秒再松开。只读：按着 ⌘ 时每 0.1 秒看一次——程序坞顶层子元素的角色 / 子角色（变了才打）、按
  /// SwitcherWatcher 的找法找 AXProcessSwitcherList、找到了打选中那项的标题 / AXURL / 全部属性名、那一排的位置，
  /// 屏上层级不是 0 的窗口里新出现的（谁画的切换器）。看到切换器累计 3 秒或三分钟到了就停。
  /// `TEST_RUNNER_KITTY_SWITCHER_PROBE=1`（和上面的分开开关：它要人按键）
  @Test(.enabled(if: ProcessInfo.processInfo.environment["KITTY_SWITCHER_PROBE"] == "1"))
  func switcher() async throws {
    say("授权：辅助功能 \(Permissions.isAccessibilityTrusted)；三分钟内按住 ⌘ 按几下 Tab，停一两秒再松开")
    var lastTop = ""
    var seenWindows = Set<String>()
    var printedAttributes = false
    var lastSelection = ""
    var found = 0
    var held = 0
    for _ in 0..<1800 {
      try await Task.sleep(for: .milliseconds(100))
      guard NSEvent.modifierFlags.contains(.command) else { continue }
      held += 1
      // 屏上层级不是 0 的窗口（切换器是谁画的、在哪一层）
      let windows =
        CGWindowListCopyWindowInfo([.optionOnScreenOnly], kCGNullWindowID) as? [[String: Any]] ?? []
      for info in windows {
        let layer = info[kCGWindowLayer as String] as? Int ?? 0
        guard layer != 0 else { continue }
        let owner = info[kCGWindowOwnerName as String] as? String ?? "?"
        let bounds = info[kCGWindowBounds as String] as? [String: Double] ?? [:]
        let key = "\(owner) 层 \(layer) \(Int(bounds["Width"] ?? 0))×\(Int(bounds["Height"] ?? 0))"
        if seenWindows.insert(key).inserted { say("按着 ⌘ 时的窗口：\(key)") }
      }
      guard let dock = DockWatcher.dockElement() else {
        say("拿不到程序坞（没授权？）")
        continue
      }
      let children = DockWatcher.value(dock, kAXChildrenAttribute) as? [AXUIElement] ?? []
      let top = children.map {
        "\(DockWatcher.value($0, kAXRoleAttribute) as? String ?? "-")/\(DockWatcher.value($0, kAXSubroleAttribute) as? String ?? "-")"
      }.joined(separator: " ")
      if top != lastTop {
        say("程序坞顶层：\(top)")
        lastTop = top
      }
      guard let list = SwitcherWatcher.findList(in: dock, depth: 3) else { continue }
      found += 1
      let items = DockWatcher.value(list, kAXChildrenAttribute) as? [AXUIElement] ?? []
      let selected = (DockWatcher.value(list, kAXSelectedChildrenAttribute) as? [AXUIElement])?
        .first
      let title = selected.flatMap { DockWatcher.value($0, kAXTitleAttribute) as? String } ?? "-"
      let url = selected.flatMap { DockWatcher.value($0, kAXURLAttribute) as? URL }
      let origin = DockWatcher.point(list, kAXPositionAttribute)
      let size = DockWatcher.size(list, kAXSizeAttribute)
      let line =
        "切换器：\(items.count) 项，选中「\(title)」URL \(url?.lastPathComponent ?? "无")，"
        + "位置 \(origin.map { "\($0)" } ?? "无") 大小 \(size.map { "\($0)" } ?? "无")"
      if line != lastSelection {
        say(line)
        lastSelection = line
      }
      if !printedAttributes, let element = selected ?? items.first {
        var names: CFArray?
        AXUIElementCopyAttributeNames(element, &names)
        say("选中那项的属性：\((names as? [String] ?? []).joined(separator: " "))")
        printedAttributes = true
      }
      if found >= 30 { break }
    }
    say("按着 ⌘ 共 \(held / 10) 秒，读到切换器 \(found) 次")
  }

  /// 程序坞右边「最小化的窗口」那几格（2026-12-09，停上去也弹预览的评估）：每一格的全部属性、能不能配回是哪个 App 的哪扇窗口、
  /// 那扇窗口私有接口截不截得到；再看 20 秒程序坞的选中（停到那几格上选中会不会跟着变）。只读、不动窗口。
  /// 跑之前先最小化一两扇窗口；开跑后 20 秒内鼠标在程序坞的 App 图标和右边那几格之间来回停一停
  @Test(.enabled(if: DockPreviewProbeTests.isEnabled)) func minimized() async throws {
    say(
      "授权：辅助功能 \(Permissions.isAccessibilityTrusted) 屏幕录制 \(Permissions.isScreenRecordingAllowed)")
    guard let dock = DockWatcher.dockElement() else { return say("拿不到程序坞") }
    let lists = DockWatcher.lists(of: dock)
    var cells: [(title: String, element: AXUIElement)] = []
    for list in lists {
      for item in DockWatcher.value(list, kAXChildrenAttribute) as? [AXUIElement] ?? [] {
        guard
          DockWatcher.value(item, kAXSubroleAttribute) as? String
            == kAXMinimizedWindowDockItemSubrole
        else { continue }
        let title = DockWatcher.value(item, kAXTitleAttribute) as? String ?? ""
        cells.append((title, item))
        var names: CFArray?
        AXUIElementCopyAttributeNames(item, &names)
        say("最小化那一格「\(title)」属性：")
        for name in names as? [String] ?? [] {
          let value = DockWatcher.value(item, name).map { "\($0)" } ?? "（读不到）"
          say("    \(name) = \(value.prefix(160))")
        }
        var actions: CFArray?
        AXUIElementCopyActionNames(item, &actions)
        say("    动作：\((actions as? [String] ?? []).joined(separator: " "))")
      }
    }
    say("最小化的格子共 \(cells.count) 个")

    for cell in cells {
      let children = DockWatcher.value(cell.element, kAXChildrenAttribute) as? [AXUIElement] ?? []
      say("格子「\(cell.title)」子元素 \(children.count) 个")
    }

    // 窗口服务器全表里的名字（程序坞那一格的标题可能是它，不是辅助功能的 AXTitle）
    let server =
      CGWindowListCopyWindowInfo([.optionAll, .excludeDesktopElements], kCGNullWindowID)
      as? [[String: Any]] ?? []
    var serverNames: [CGWindowID: String] = [:]
    for info in server {
      guard let number = info[kCGWindowNumber as String] as? Int,
        let id = CGWindowID(exactly: number)
      else { continue }
      serverNames[id] = info[kCGWindowName as String] as? String ?? ""
    }

    // 每个 App 列出来的最小化窗口，和格子按标题配（辅助功能的标题、全表的名字各配一次）
    let lister = DockWindows()
    var owners: [String: [String]] = [:]
    for app in NSWorkspace.shared.runningApplications where app.activationPolicy == .regular {
      for window in lister.list(app) where window.state == .minimized {
        let raw = WindowServer.capture(window.id)
        let rawState = raw.map { WindowShots.isBlank($0) ? "全透明" : "有内容" } ?? "没截到"
        let name = serverNames[window.id] ?? "（全表里没有）"
        say(
          "\(app.localizedName ?? "?") 最小化 #\(window.id) AX「\(window.title)」全表「\(name)」\(Int(window.size.width))×\(Int(window.size.height)) 桌面 \(WindowServer.place(of: window.id).map { "\($0)" } ?? "?") 原图 \(rawState)"
        )
        owners[window.title, default: []].append("\(app.localizedName ?? "?") #\(window.id) AX")
        owners[name, default: []].append("\(app.localizedName ?? "?") #\(window.id) 全表")
      }
    }
    for cell in cells {
      say("格子「\(cell.title)」按标题配到：\(owners[cell.title]?.joined(separator: "，") ?? "无")")
    }

    say("接下来 45 秒：鼠标在 App 图标和最小化那几格之间来回停一停")
    var last = ""
    for _ in 0..<450 {
      try await Task.sleep(for: .milliseconds(100))
      let selected = lists.firstNonNil {
        (DockWatcher.value($0, kAXSelectedChildrenAttribute) as? [AXUIElement])?.first
      }
      // 格子自己的 AXSelected（选中列表里没有它时，看它自己报不报）
      let flagged = cells.filter {
        DockWatcher.value($0.element, kAXSelectedAttribute) as? Bool == true
      }
      let line =
        (selected.map {
          "\(DockWatcher.value($0, kAXSubroleAttribute) as? String ?? "-")「\(DockWatcher.value($0, kAXTitleAttribute) as? String ?? "")」"
        } ?? "没选中") + (flagged.isEmpty ? "" : "；最小化格子自己报选中：\(flagged.map(\.title))")
      if line != last {
        say("选中：\(line)")
        last = line
      }
    }
  }

  /// 某几个 App 为什么不弹（2026-12-09 用户报 Telegram、微信）：辅助功能里的窗口原样（没过 merge 的筛选）、窗口服务器全表里它的
  /// 每一扇（名字、层级、在不在屏上、在哪个桌面、截不截得到）、merge 之后剩下的；程序坞上它的图标和最小化的那几格配不配得上。
  /// 只读、不用人停鼠标。App 名用 TEST_RUNNER_KITTY_DOCK_PROBE_APPS（逗号分开、名字或 bundle id 含这几个字就算），默认 Telegram、微信
  @Test(.enabled(if: DockPreviewProbeTests.isEnabled)) func apps() async throws {
    let wanted =
      (ProcessInfo.processInfo.environment["KITTY_DOCK_PROBE_APPS"] ?? "Telegram,WeChat,微信")
      .split(separator: ",").map { $0.lowercased() }
    let apps = NSWorkspace.shared.runningApplications.filter { app in
      let names = [app.localizedName, app.bundleIdentifier].compactMap { $0?.lowercased() }
      return wanted.contains { key in names.contains { $0.contains(key) } }
    }
    say(
      "授权：辅助功能 \(Permissions.isAccessibilityTrusted) 屏幕录制 \(Permissions.isScreenRecordingAllowed)")
    let server =
      CGWindowListCopyWindowInfo([.optionAll, .excludeDesktopElements], kCGNullWindowID)
      as? [[String: Any]] ?? []
    let lister = DockWindows()
    for app in apps {
      let pid = app.processIdentifier
      say(
        "== \(app.localizedName ?? "?") pid \(pid) \(app.bundleIdentifier ?? "-") 策略 \(app.activationPolicy.rawValue) 隐藏 \(app.isHidden) 路径 \(app.bundleURL?.path ?? "-")"
      )
      let element = AXUIElementCreateApplication(pid)
      let windows = DockWatcher.value(element, kAXWindowsAttribute) as? [AXUIElement]
      say("  辅助功能窗口 \(windows.map { "\($0.count)" } ?? "读不到")")
      for window in windows ?? [] {
        let origin = DockWatcher.point(window, kAXPositionAttribute) ?? .zero
        let size = DockWatcher.size(window, kAXSizeAttribute) ?? .zero
        say(
          "    #\(WindowServer.windowID(of: window).map { "\($0)" } ?? "无编号") 「\(DockWatcher.value(window, kAXTitleAttribute) as? String ?? "")」 \(DockWatcher.value(window, kAXRoleAttribute) as? String ?? "-")/\(DockWatcher.value(window, kAXSubroleAttribute) as? String ?? "-") 最小化 \(DockWatcher.value(window, kAXMinimizedAttribute).map { "\($0)" } ?? "-") \(Int(origin.x)),\(Int(origin.y)) \(Int(size.width))×\(Int(size.height))"
        )
      }
      say("  全表：")
      for info in server where info[kCGWindowOwnerPID as String] as? Int32 == pid {
        guard let number = info[kCGWindowNumber as String] as? Int,
          let id = CGWindowID(exactly: number)
        else { continue }
        let bounds = info[kCGWindowBounds as String] as? [String: Double] ?? [:]
        let layer = info[kCGWindowLayer as String] as? Int ?? 0
        let raw = layer == 0 ? WindowServer.capture(id) : nil
        let shot = layer != 0 ? "-" : raw.map { WindowShots.isBlank($0) ? "全透明" : "有内容" } ?? "没截到"
        say(
          "    #\(id)「\(info[kCGWindowName as String] as? String ?? "")」层 \(layer) 透明度 \(info[kCGWindowAlpha as String] as? Double ?? -1) 在屏上 \(info[kCGWindowIsOnscreen as String] as? Bool ?? false) 桌面 \(WindowServer.place(of: id).map { "\($0)" } ?? "?") \(Int(bounds["Width"] ?? 0))×\(Int(bounds["Height"] ?? 0)) 截图 \(shot)"
        )
      }
      let listed = lister.list(app)
      say(
        "  预览会列出 \(listed.count) 扇：\(listed.map { "#\($0.id) \($0.state)「\($0.title)」" }.joined(separator: "，"))"
      )
    }
    // 程序坞上这几个 App 的图标（AXURL 配不配得上进程）和全部最小化的格子
    guard let dock = DockWatcher.dockElement() else { return say("拿不到程序坞") }
    for list in DockWatcher.lists(of: dock) {
      for item in DockWatcher.value(list, kAXChildrenAttribute) as? [AXUIElement] ?? [] {
        let subrole = DockWatcher.value(item, kAXSubroleAttribute) as? String ?? "-"
        let title = DockWatcher.value(item, kAXTitleAttribute) as? String ?? ""
        if subrole == kAXMinimizedWindowDockItemSubrole {
          let candidates = DockWindows.minimizedCandidates(titled: title)
          let picked = DockWindows.minimizedWindow(among: candidates) { pid in
            guard let app = NSRunningApplication(processIdentifier: pid) else { return [] }
            return Set(lister.list(app).filter { $0.state == .minimized }.map(\.id))
          }
          say(
            "最小化格子「\(title)」候选 \(candidates.map { "pid \($0.pid) #\($0.id)" })，挑中 \(picked.map { "#\($0.id)" } ?? "无（不弹）")"
          )
        } else if subrole == kAXApplicationDockItemSubrole {
          let url = DockWatcher.value(item, kAXURLAttribute) as? URL
          guard
            let app = apps.first(where: {
              $0.bundleURL?.lastPathComponent == url?.lastPathComponent
            })
          else { continue }
          say(
            "图标「\(title)」AXURL \(url?.path ?? "无") 进程路径 \(app.bundleURL?.path ?? "无") 路径相同 \(url?.standardizedFileURL == app.bundleURL?.standardizedFileURL)"
          )
        }
      }
    }
  }

  /// 窗口切换器（2026-12-14）一次把所有开着的普通 App 的窗口列一遍要多久（按快捷键到面板出来之间在主线程做的那一段）：
  /// 连跑 5 遍，打每遍总耗时、几个 App、几扇窗口、在屏上的几扇，和最慢的三个 App 各多久。只读
  @Test(.enabled(if: DockPreviewProbeTests.isEnabled)) func switcherList() {
    let apps = NSWorkspace.shared.runningApplications.filter {
      $0.activationPolicy == .regular && !$0.isTerminated && $0.processIdentifier != getpid()
    }
    let lister = DockWindows()
    for round in 1...5 {
      let start = CACurrentMediaTime()
      let listing = lister.list(apps, slowAfter: WindowSwitcher.slowRead)
      let total = (CACurrentMediaTime() - start) * 1000
      let windows = listing.groups.map(\.windows.count).reduce(0, +)
      say(
        "switcher 第 \(round) 遍 \(String(format: "%.1f", total)) ms：\(apps.count) 个 App、\(windows) 扇、在屏 \(listing.zOrder.count)、慢 \(listing.slow.count)"
      )
    }
    var each: [(String, Double)] = []
    for app in apps {
      let start = CACurrentMediaTime()
      _ = lister.list(app)
      each.append((app.localizedName ?? "?", (CACurrentMediaTime() - start) * 1000))
    }
    for (name, ms) in each.sorted(by: { $0.1 > $1.1 }).prefix(3) {
      say("switcher 单个 \(name) \(String(format: "%.1f", ms)) ms")
    }
  }

  /// 窗口切换器的「最近用过」（WindowRecency）：对一遍要多久、排第一的是不是前台 App 屏上的窗口。只读
  @Test(.enabled(if: DockPreviewProbeTests.isEnabled)) func recency() {
    let recency = WindowRecency()
    recency.start()
    defer { recency.stop() }
    for round in 1...5 {
      let start = CACurrentMediaTime()
      recency.refresh()
      say(
        "recency 第 \(round) 遍 \(String(format: "%.1f", (CACurrentMediaTime() - start) * 1000)) ms：\(recency.windows.count) 扇"
      )
    }
    let screen = DockWindows.normalScreenWindows()
    let front = NSWorkspace.shared.frontmostApplication?.processIdentifier
    let first = screen.first { $0.id == recency.windows.first }
    say("recency 排第一的是前台 App 的：\(first?.pid == front)；屏上 \(screen.count) 扇")
    #expect(Set(screen.map(\.id)).isSubset(of: recency.windows))
  }

  @Test(.enabled(if: DockPreviewProbeTests.isEnabled)) func measure() async throws {
    say(
      "授权：辅助功能 \(Permissions.isAccessibilityTrusted) 屏幕录制 \(Permissions.isScreenRecordingAllowed)")
    say(
      "私有接口不在的：\(WindowServer.missing.isEmpty ? "无" : WindowServer.missing.joined(separator: " "))")

    if let dock = DockWatcher.dockElement() {
      let lists = DockWatcher.lists(of: dock)
      say("程序坞列表 \(lists.count) 个")
      for list in lists {
        let items = DockWatcher.value(list, kAXChildrenAttribute) as? [AXUIElement] ?? []
        var subroles: [String: Int] = [:]
        var withURL = 0
        for item in items {
          let subrole = DockWatcher.value(item, kAXSubroleAttribute) as? String ?? "-"
          subroles[subrole, default: 0] += 1
          if subrole == "AXApplicationDockItem", DockWatcher.value(item, kAXURLAttribute) is URL {
            withURL += 1
          }
        }
        say(
          "  图标 \(items.count)：\(subroles.sorted { $0.key < $1.key }.map { "\($0.key)×\($0.value)" }.joined(separator: " "))；App 图标带 AXURL 的 \(withURL)"
        )
        let selected = DockWatcher.value(list, kAXSelectedChildrenAttribute) as? [AXUIElement]
        say("  选中属性读得到 \(selected != nil)（现在选中 \(selected?.count ?? 0) 个）")
        if let first = items.first(where: {
          DockWatcher.value($0, kAXSubroleAttribute) as? String == "AXApplicationDockItem"
        }) {
          let origin = DockWatcher.point(first, kAXPositionAttribute) ?? .zero
          let size = DockWatcher.size(first, kAXSizeAttribute) ?? .zero
          say(
            "  第一个 App 图标「\(DockWatcher.value(first, kAXTitleAttribute) as? String ?? "")」\(origin) \(size)"
          )
        }
      }
      let watcher = DockWatcher()
      say("观察者挂上 \(watcher.start())")
      watcher.stop()
    } else {
      say("拿不到程序坞（没有辅助功能授权，或程序坞没在跑）")
    }

    let lister = DockWindows()
    let shots = WindowShots()
    let box = CGSize(width: 520, height: 280)
    var listTimes: [Double] = []
    var shotTimes: [Double] = []
    var blanks: [String] = []
    var failed: [String] = []
    let apps = NSWorkspace.shared.runningApplications.filter {
      $0.activationPolicy == .regular && $0.processIdentifier != getpid()
    }
    for app in apps {
      let start = Date()
      let windows = lister.list(app)
      listTimes.append(Date().timeIntervalSince(start) * 1000)
      guard !windows.isEmpty else { continue }
      var states: [String: Int] = [:]
      for window in windows { states["\(window.state)", default: 0] += 1 }
      say(
        "\(app.localizedName ?? "?")：\(windows.count) 扇 \(states.sorted { $0.key < $1.key }.map { "\($0.key)×\($0.value)" }.joined(separator: " "))，列用 \(String(format: "%.1f", listTimes.last ?? 0)) ms"
      )
      for window in windows.prefix(4) {
        // 私有接口截出来的原图：分清「全透明」（最小化的窗口可能这样）和「没截到」；shoot 把全透明当没截到
        let raw = WindowServer.capture(window.id)
        let rawState = raw.map { WindowShots.isBlank($0) ? "全透明" : "有内容" } ?? "没截到"
        if raw.map(WindowShots.isBlank) == true {
          blanks.append("\(app.localizedName ?? "?") #\(window.id) \(window.state)")
        }
        let shotStart = Date()
        let image = await shots.shoot(window, maxPixels: box)
        let elapsed = Date().timeIntervalSince(shotStart) * 1000
        if image != nil {
          shotTimes.append(elapsed)
        } else {
          failed.append("\(app.localizedName ?? "?") #\(window.id) \(window.state)")
        }
        say(
          "    #\(window.id) \(window.state) \(Int(window.size.width))×\(Int(window.size.height)) 桌面 \(WindowServer.place(of: window.id).map { "\($0)" } ?? "?") 原图 \(rawState) 缩略图 \(image.map { "\($0.width)×\($0.height)" } ?? "无") \(String(format: "%.1f", elapsed)) ms"
        )
      }
    }
    func summary(_ values: [Double]) -> String {
      let sorted = values.sorted()
      guard !sorted.isEmpty else { return "无" }
      return String(
        format: "中位 %.1f ms，最长 %.1f ms（%d 次）", sorted[sorted.count / 2], sorted.last ?? 0,
        sorted.count)
    }
    say("列窗口 \(summary(listTimes))")
    say(
      "截缩略图 \(summary(shotTimes))，原图全透明 \(blanks.count)：\(blanks.joined(separator: "，"))；没截到 \(failed.count)：\(failed.joined(separator: "，"))"
    )
  }
}

/// 面板占多少内存（第 3 批；同一个开关 TEST_RUNNER_KITTY_DOCK_PROBE=1）：屏上量——屏外的窗口系统不画图层，量出来偏小
/// （MemoryProbeTests 文件头第 4 个坑）。面板摆在主屏右上角、透明度 0.02、不接鼠标、不当 key，约两秒；填 14 扇窗口
/// （换成两排）的合成缩略图，量「弹出 → 收起（清内容）→ 放掉整块面板」各阶段的 phys_footprint，做两遍。
/// 同步跑、每阶段包 autoreleasepool、嵌套跑环等画完（同 MemoryProbeTests 的第 2 个坑）
@MainActor
struct DockPreviewMemoryProbeTests {
  nonisolated private static var isEnabled: Bool {
    ProcessInfo.processInfo.environment["KITTY_DOCK_PROBE"] == "1"
  }

  private func footprint() -> Double {
    var info = task_vm_info_data_t()
    var count = mach_msg_type_number_t(
      MemoryLayout<task_vm_info_data_t>.size / MemoryLayout<natural_t>.size)
    let status = withUnsafeMutablePointer(to: &info) {
      $0.withMemoryRebound(to: integer_t.self, capacity: Int(count)) {
        task_info(mach_task_self_, task_flavor_t(TASK_VM_INFO), $0, &count)
      }
    }
    return status == KERN_SUCCESS ? Double(info.phys_footprint) / 1_048_576 : 0
  }

  private func spin(_ seconds: TimeInterval) {
    let end = Date().addingTimeInterval(seconds)
    while Date() < end { RunLoop.main.run(until: Date().addingTimeInterval(0.05)) }
  }

  private func image(_ size: CGSize) -> CGImage? {
    let context = CGContext(
      data: nil, width: Int(size.width), height: Int(size.height), bitsPerComponent: 8,
      bytesPerRow: 0, space: CGColorSpaceCreateDeviceRGB(),
      bitmapInfo: CGImageAlphaInfo.premultipliedFirst.rawValue
        | CGBitmapInfo.byteOrder32Little.rawValue)
    context?.setFillColor(NSColor.systemTeal.cgColor)
    context?.fill(CGRect(origin: .zero, size: size))
    return context?.makeImage()
  }

  @Test(.enabled(if: DockPreviewMemoryProbeTests.isEnabled)) func memory() throws {
    let screen = try #require(NSScreen.screens.first)
    let windows = (1...14).map {
      DockWindow(
        id: CGWindowID(900 + $0), title: "文稿 \($0)", state: .shown,
        size: CGSize(width: 1600, height: 1000))
    }
    let base = footprint()
    print(String(format: "dock-probe memory 开始 %.1f MB", base))
    let preview = DockPreview()
    for round in 1...2 {
      var shown = 0.0
      autoreleasepool {
        let panel = preview.makePanel()
        let model = preview.model
        model.appName = "探针"
        model.plan = DockPreviewLayout.plan(
          windows.map(\.size), edge: .bottom, along: 1100, across: 860)
        model.windows = Array(windows.prefix(model.plan.thumbs.count))
        for (window, thumb) in zip(model.windows, model.plan.thumbs) {
          model.images[window.id] = image(
            CGSize(
              width: thumb.width * screen.backingScaleFactor,
              height: thumb.height * screen.backingScaleFactor))
        }
        let size = model.plan.panel
        panel.setFrame(
          NSRect(
            x: screen.frame.maxX - size.width, y: screen.frame.maxY - size.height,
            width: size.width,
            height: size.height), display: false)
        panel.alphaValue = 0.02
        panel.ignoresMouseEvents = true
        panel.orderFrontRegardless()
        spin(1)
        shown = footprint()
      }
      autoreleasepool {
        preview.hide(animated: false)  // 收起：orderOut + 清内容（面板留着）
        spin(0.5)
      }
      let hidden = footprint()
      autoreleasepool {
        preview.reclaim()  // 空闲回收：缓存 + 收着的面板整块放掉
        spin(0.5)
      }
      let released = footprint()
      print(
        String(
          format:
            "dock-probe memory 第 %d 遍：弹出（%.0f × %.0f 点，%d 张）+%.1f MB → 收起后 +%.1f → 放掉面板后 +%.1f",
          round, preview.model.plan.panel.width, preview.model.plan.panel.height, windows.count,
          shown - base, hidden - base, released - base))
    }
  }
}
