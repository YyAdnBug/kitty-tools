// 泄漏探针（2026-12-09，按需开，平时不跑）：查「用一次就多一份、永远不还」的东西。两个函数：
//   cycles()   三块主面板照 App 的做法（面板和模型一直留着）各开关 12 轮、每轮做点事：第 2 轮后和第 12 轮后各数一遍
//              本 App 的对象（/usr/bin/heap 数自己），涨了的类列出来（一轮一份 = 涨 10 个），footprint 并排
//   families() 把截图自检里各族界面渲染一遍（每族建完窗口、模型就放手）：每族之后数一遍本 App 的对象、跑一次 /usr/bin/leaks，
//              放手后还活着的、成了环没人引用的列出来
// 结果写在 <目录>/report.md，每步的 heap / leaks 原文在 <目录>/raw/。用法（目录写绝对路径）：
//   TEST_RUNNER_KITTY_LEAK_PROBE_DIR=/tmp/kitty-leak TEST_RUNNER_KITTY_SNAPSHOT_DIR=/tmp/kitty-leak/shots \
//     xcodebuild -project macos/KittyTools.xcodeproj -scheme KittyTools test \
//     -only-testing:'KittyToolsTests/LeakProbeTests/cycles()' -only-testing:'KittyToolsTests/LeakProbeTests/families()'
// leaks 报告要带分配时的调用栈，再加 TEST_RUNNER_MallocStackLogging=1（慢一些、多占内存）。
// 窗口都在屏幕外、不当 key（同截图自检）；库、偏好、图片都是临时的。families() 跑完整套截图自检，约十来分钟、CPU 占用高。
// 和真机的差别：Debug 构建；面板接线照 MemoryProbeTests 另写了一份（不是 AppDelegate 本身）；翻译不联网（结果卡直接摆好）。

import AppKit
import SwiftUI
import Testing

@testable import KittyTools

nonisolated private let leakDirectory = ProcessInfo.processInfo.environment[
  "KITTY_LEAK_PROBE_DIR"
].map { URL(filePath: $0, directoryHint: .isDirectory) }

private let parked = NSPoint(x: -20000, y: -20000)

@Suite(.serialized, .enabled(if: leakDirectory != nil))
struct LeakProbeTests {
  @Test func cycles() async throws {
    let log = try LeakLog(name: "cycles")
    let suite = "kitty-leak-probe-\(UUID().uuidString)"
    let prefs = try #require(UserDefaults(suiteName: suite))
    defer { prefs.removePersistentDomain(forName: suite) }
    let scratch = FileManager.default.temporaryDirectory.appending(path: suite)
    defer { try? FileManager.default.removeItem(at: scratch) }
    let images = ImageStore(directory: scratch.appending(path: "images"))
    try FileManager.default.createDirectory(at: images.directory, withIntermediateDirectories: true)
    let store = try ClipboardStore(db: Database(path: ":memory:"), images: images)
    for index in 0..<40 {
      var item = ClipItem(kind: .text, sourceName: "备忘录", sourceBundleID: "com.apple.Notes")
      item.text = index % 2 == 0 ? "第 \(index) 条：泄漏探针的测试文字" : "{\"index\": \(index)}"
      item.copiedAt = .now.addingTimeInterval(-Double(index) * 60)
      store.record(item)
    }
    let items = store.items

    // 三块主面板，接线同 MemoryProbeTests（同 AppDelegate：面板、模型一直留着，收起时 onHide）
    let clip = ClipboardPanelModel(store: store)
    let clipPanel = OverlayPanel(
      size: NSSize(width: ClipboardPanelView.width, height: 520), topAnchored: true,
      autoHide: .clickOutside, isPinned: { true },
      content: ClipboardPanelView(model: clip).defaultAppStorage(prefs))
    clipPanel.onHide = { [unowned clip] in clip.reset() }
    clip.hidePanel = { [weak clipPanel] in clipPanel?.hide() }
    clip.resize = { [weak clipPanel] in clipPanel?.setContentHeight($0, animated: true) }

    let launcher = LauncherModel(
      usage: try LauncherUsage(db: Database(path: ":memory:")), apps: AppCatalog.scan())
    launcher.boundHotKey = { $0.defaultHotKey }
    let launcherPanel = OverlayPanel(
      size: NSSize(width: 720, height: 480), topAnchored: true, autoHide: .clickOutside,
      isPinned: { true }, content: LauncherPanelView(model: launcher).defaultAppStorage(prefs))
    launcherPanel.onHide = { [unowned launcher] in launcher.didHide() }
    launcher.hidePanel = { [weak launcherPanel] in launcherPanel?.hide() }
    launcher.resize = { [weak launcherPanel] in
      launcherPanel?.setContentHeight($0, animated: true)
    }

    let services = TranslateServiceStore(services: [.zhipu, .builtin(.google), .builtin(.deepl)])
    let history = try HistoryStore(db: Database(path: ":memory:"))
    let translate = TranslateCoordinator(services: services, history: history)
    let speaker = Speaker()
    let translatePanel = OverlayPanel(
      size: NSSize(width: 420, height: 560), minSize: NSSize(width: 360, height: 200),
      autoHide: .resignKey, isPinned: { true },
      content: TranslatePanelView(coordinator: translate, speaker: speaker, resize: { _, _ in })
        .defaultAppStorage(prefs))
    translatePanel.onHide = { [unowned translate, unowned speaker] in
      translate.cancel()
      speaker.stop()
    }

    func show(_ panel: OverlayPanel) {
      panel.setFrameOrigin(parked)
      panel.present(makingKey: false, keepsPlace: true)
    }
    let only = ProcessInfo.processInfo.environment["KITTY_LEAK_ONLY"]
    // 刘海岛（只在 KITTY_LEAK_ONLY=island 时）：摆出来的岛挂在屏外窗口里，连出几条提示（成功 / 进行中 / 出错，符号会换）
    let island = Island(showing: nil, geometry: .capsule(menuBar: 24))
    let islandWindow = NSWindow(
      contentRect: NSRect(origin: parked, size: NSSize(width: 600, height: 200)),
      styleMask: [.borderless], backing: .buffered, defer: false)
    islandWindow.isReleasedWhenClosed = false
    if only == "island" {
      islandWindow.contentView = NSHostingView(rootView: IslandView(island: island))
      islandWindow.orderFrontRegardless()
    }
    func islandRound(_ index: Int) async {
      island.show("已拷贝", detail: "第 \(index) 条", tone: .success)
      await settle(0.8)
      island.show("正在识别…", tone: .progress)
      await settle(0.8)
      island.show("没有识别到文字", detail: "可以把选区框大一些再试", tone: .warning)
      await settle(0.8)
      island.show("翻译失败", detail: "网络不通", tone: .error)
      await settle(1.2)
    }
    func round(_ index: Int) async {
      if only == "island" { return await islandRound(index) }
      if only == nil || only == "clip" { await clipRound(index) }
      if only == nil || only == "launcher" { await launcherRound() }
      if only == nil || only == "translate" { await translateRound(index) }
    }
    func clipRound(_ index: Int) async {
      show(clipPanel)
      clip.select(items[index % items.count])
      await settle(0.3)
      clip.query = "第"
      await settle(0.3)
      clip.query = ""
      clipPanel.hide()
      await settle(0.3)
    }
    func launcherRound() async {
      launcher.prepareForShow()
      show(launcherPanel)
      for query in ["s", "1+2*3", "设置", ""] {
        launcher.query = query
        await settle(0.25)
      }
      launcherPanel.hide()
      await settle(0.3)
    }
    func translateRound(_ index: Int) async {
      translate.beginInput()
      translate.sourceText = "round \(index): SwiftUI lets you describe your interface."
      translate.translatedSource = translate.sourceText
      translate.detected = .en
      translate.target = .zhHans
      translate.cards = services.services.map {
        .init(service: $0, state: .done("第 \(index) 轮的译文"))
      }
      show(translatePanel)
      await settle(0.4)
      translatePanel.hide()
      await settle(0.3)
    }

    await round(0)
    await round(1)
    await settle(2)
    var previous = try await log.snapshot("第 2 轮后", leaks: false, all: true)
    let early = previous
    // 再开关 30 轮、每 10 轮数一次：一直涨的是漏，涨几轮就平的是缓存装满了
    let blocks = Int(ProcessInfo.processInfo.environment["KITTY_LEAK_BLOCKS"] ?? "") ?? 3
    for block in 0..<blocks {
      for index in (2 + block * 10)..<(12 + block * 10) { await round(index) }
      await settle(3)
      let now = try await log.snapshot(
        "第 \(12 + block * 10) 轮后", leaks: block == blocks - 1, all: true)
      log.diff(from: previous, to: now, title: "又开关了 10 轮（到第 \(12 + block * 10) 轮）", flagAt: 10)
      previous = now
    }
    log.diff(
      from: early, to: previous, title: "第 2 轮 → 第 \(2 + blocks * 10) 轮（多开关了 \(blocks * 10) 轮）",
      flagAt: blocks * 10)
    if ProcessInfo.processInfo.environment["MallocStackLogging"] != nil { try log.stacks() }
    log.finish()
    withExtendedLifetime((clipPanel, launcherPanel, translatePanel, clip, launcher, translate)) {}
    withExtendedLifetime((island, islandWindow)) {}
  }

  @Test func families() async throws {
    let log = try LeakLog(name: "families")
    let probe = SnapshotProbeTests()
    await settle(2)
    let baseline = try await log.snapshot("开始之前", leaks: true)
    var previous = baseline
    let families: [(String, () async throws -> Void)] = [
      ("状态屏", { try probe.statusScreen() }),
      ("状态屏设置、快捷键页", { try probe.statusScreenSettings() }),
      ("选状态的面板", { try probe.statusPicker() }),
      ("提醒", { try probe.reminders() }),
      ("主界面", { try probe.home() }),
      ("主界面排布", { try probe.homeLayout() }),
      ("便签", { try probe.notes() }),
      ("便签边缘那叠", { try probe.notesDeck() }),
      ("浮动便签", { try probe.notesFloat() }),
      ("启动台", { try probe.launchpad() }),
      ("程序坞预览", { try probe.dockPreview() }),
      ("App 快捷键", { try probe.appShortcuts() }),
      ("同步", { try probe.sync() }),
      ("插件页", { try probe.plugins() }),
      ("功能开关", { try probe.features() }),
      ("触控板手势", { try probe.trackpadGestures() }),
      ("访达右键设置", { try probe.finderMenuSettings() }),
      ("新功能", { try probe.whatsNew() }),
      ("转文字", { try probe.transcribe() }),
      ("晾衣绳", { try await probe.clothesline() }),
      ("启动器脚本", { try await probe.launcherScripts() }),
      ("截图圆角", { try await probe.windowCorners() }),
      ("主面板全套（剪贴板 / 启动器 / 翻译 / 截图 / 设置…）", { try await probe.renderPanels() }),
    ]
    for (name, render) in families {
      do { try await render() } catch { log.line("- \(name)：渲染出错 \(error)（照样往下数）") }
      await settle(2)
      let now = try await log.snapshot(name, leaks: true)
      log.diff(from: previous, to: now, title: "\(name) 渲染完、放手之后", flagAt: 1)
      previous = now
    }
    log.diff(from: baseline, to: previous, title: "全部渲染完 vs 开始之前", flagAt: 1)
    log.finish()
  }
}

/// 让跑环转一会儿：自动释放池清掉、延后的释放和动画回调走完
@MainActor private func settle(_ seconds: Double) async {
  try? await Task.sleep(for: .seconds(seconds))
}

/// 一次读数：本 App 的对象（类名 → 个数、字节）、footprint、leaks 的总数
private struct LeakSnapshot {
  var label: String
  var objects: [String: (count: Int, bytes: Int)]
  var footprint: Int
  var windows: Int
  var leaks: (count: Int, bytes: String, roots: [String])?
  /// footprint 工具的分类（Dirty 列，字节）
  var categories: [String: Int] = [:]
}

@MainActor private final class LeakLog {
  let directory: URL
  let raw: URL
  private var text = ""
  private var step = 0
  private let name: String

  init(name: String) throws {
    let base = try #require(leakDirectory)
    directory = base
    raw = base.appending(path: "raw")
    self.name = name
    try FileManager.default.createDirectory(at: raw, withIntermediateDirectories: true)
    text = "\n## \(name)（\(Date.now.formatted(date: .numeric, time: .standard))）\n\n"
  }

  func line(_ string: String) { text += string + "\n" }

  func snapshot(_ label: String, leaks runLeaks: Bool, all: Bool = false) async throws
    -> LeakSnapshot
  {
    step += 1
    let pid = String(ProcessInfo.processInfo.processIdentifier)
    let tag = "\(name)-\(String(format: "%02d", step))"
    let heapFile = raw.appending(path: "\(tag)-heap.txt")
    try run("/usr/bin/heap", [pid], to: heapFile)
    let objects = Self.ours(
      in: (try? String(contentsOf: heapFile, encoding: .utf8)) ?? "", all: all)
    let footprintFile = raw.appending(path: "\(tag)-footprint.txt")
    try run("/usr/bin/footprint", [pid], to: footprintFile)
    let categories = Self.categories(
      in: (try? String(contentsOf: footprintFile, encoding: .utf8)) ?? "")
    var leakSummary: (Int, String, [String])?
    if runLeaks {
      let leaksFile = raw.appending(path: "\(tag)-leaks.txt")
      try run("/usr/bin/leaks", [pid], to: leaksFile)
      leakSummary = Self.summary(of: (try? String(contentsOf: leaksFile, encoding: .utf8)) ?? "")
    }
    let snap = LeakSnapshot(
      label: label, objects: objects, footprint: Self.footprint(),
      windows: NSApp.windows.count, leaks: leakSummary, categories: categories)
    let kinds = Dictionary(grouping: NSApp.windows, by: { String(describing: type(of: $0)) })
      .map { "\($0.key) × \($0.value.count)" }.sorted().joined(separator: "、")
    var row =
      "- **\(label)**：footprint \(mb(snap.footprint))，窗口 \(snap.windows) 扇（\(kinds)），本 App 的对象 \(objects.values.map(\.count).reduce(0, +)) 个"
    if let leaks = snap.leaks {
      row += "；leaks \(leaks.count) 处 \(leaks.bytes)，其中根 \(leaks.roots.count) 个"
    }
    line(row)
    for root in snap.leaks?.roots.prefix(12) ?? [] { line("  - `\(root)`") }
    return snap
  }

  /// 两次读数之间涨了的类（涨到 flagAt 个以上的加粗）
  func diff(from early: LeakSnapshot, to late: LeakSnapshot, title: String, flagAt: Int) {
    var grown: [(String, Int, Int)] = []
    for (key, value) in late.objects {
      let before = early.objects[key] ?? (0, 0)
      let delta = value.count - before.count
      if delta > 0 { grown.append((key, delta, value.bytes - before.bytes)) }
    }
    grown.sort { $0.1 != $1.1 ? $0.1 > $1.1 : $0.2 > $1.2 }
    line(
      "\n### \(title)\n\nfootprint \(signed(late.footprint - early.footprint))，窗口 \(early.windows) → \(late.windows)；"
        + "涨了的类 \(grown.count) 个" + (grown.isEmpty ? "。" : "（前 40 个）：") + "\n")
    let moved = Set(early.categories.keys).union(late.categories.keys).map {
      ($0, (late.categories[$0] ?? 0) - (early.categories[$0] ?? 0))
    }.filter { abs($0.1) >= 512 * 1024 }.sorted { abs($0.1) > abs($1.1) }
    if !moved.isEmpty {
      line("footprint 分类：" + moved.map { "\($0.0) \(signed($0.1))" }.joined(separator: "，") + "\n")
    }
    for (key, delta, bytes) in grown.prefix(40) {
      let mark = delta >= flagAt ? "**+\(delta)**" : "+\(delta)"
      line("- \(mark)（\(signed(bytes))）`\(key.prefix(160))`")
    }
    line("")
  }

  /// 开着 MallocStackLogging 时：开关时一直涨的是 CoreGraphics 的字形位图（heap 按分配处归类成
  /// 「calloc in CGGlyphBuilderLockBitmaps」），挑 6 块用 malloc_history 看是谁画的字
  func stacks() throws {
    let pid = String(ProcessInfo.processInfo.processIdentifier)
    let list = raw.appending(path: "\(name)-addresses.txt")
    try run("/usr/bin/heap", [pid, "-addresses=calloc in CGGlyphBuilderLockBitmaps"], to: list)
    let text = (try? String(contentsOf: list, encoding: .utf8)) ?? ""
    let blocks = text.matches(of: /(0x[0-9a-f]+): calloc in CGGlyphBuilderLockBitmaps/).map {
      String($0.1)
    }
    line("\n字形位图共 \(blocks.count) 块，挑 6 块看调用栈（raw/\(name)-stacks.txt）")
    guard !blocks.isEmpty else { return }
    // 后分配的在后面（地址大致递增）：多挑后半段，开关时新长出来的
    let tail = Array(blocks.suffix(max(6, blocks.count / 2)))
    let picked = stride(from: 0, to: tail.count, by: max(1, tail.count / 6)).prefix(6).map {
      tail[$0]
    }
    try run(
      "/usr/bin/malloc_history", [pid] + picked, to: raw.appending(path: "\(name)-stacks.txt"))
  }

  func finish() {
    let file = directory.appending(path: "report.md")
    if !FileManager.default.fileExists(atPath: file.path) {
      FileManager.default.createFile(atPath: file.path, contents: Data("# 泄漏探针\n".utf8))
    }
    if let handle = try? FileHandle(forWritingTo: file) {
      handle.seekToEndOfFile()
      handle.write(Data(text.utf8))
      try? handle.close()
    }
  }

  private func run(_ tool: String, _ arguments: [String], to file: URL) throws {
    FileManager.default.createFile(atPath: file.path, contents: nil)
    let handle = try FileHandle(forWritingTo: file)
    defer { try? handle.close() }
    let process = Process()
    process.executableURL = URL(filePath: tool)
    process.arguments = arguments
    process.standardOutput = handle
    process.standardError = handle
    try process.run()
    process.waitUntilExit()
  }

  /// heap 的类表里本 App 的那些行：类名里带 KittyTools（自己的类、装着自己类型的数组 / 字典、包着自己视图的 SwiftUI 类型）
  private static func ours(in heap: String, all: Bool) -> [String: (count: Int, bytes: Int)] {
    var result: [String: (count: Int, bytes: Int)] = [:]
    let pattern = /^\s*(\d+)\s+(\d+)\s+[\d.]+\s+(.+?)\s+(ObjC|Swift|C\+\+|CFType|C)\s+(.+)$/
    for line in heap.split(separator: "\n") where all || line.contains("KittyTools") {
      guard let match = line.wholeMatch(of: pattern), let count = Int(match.1),
        let bytes = Int(match.2)
      else { continue }
      let key = String(match.3)
      let old = result[key] ?? (0, 0)
      result[key] = (old.count + count, old.bytes + bytes)
    }
    return result
  }

  /// leaks 的总数行和各个根（ROOT LEAK / ROOT CYCLE）的类型，地址去掉、同样的并成一条
  private static func summary(of leaks: String) -> (Int, String, [String]) {
    var count = 0
    var bytes = "0"
    if let match = leaks.firstMatch(of: /(\d+) leaks? for (\d+) total leaked bytes/) {
      count = Int(match.1) ?? 0
      bytes = ByteCountFormatter.string(fromByteCount: Int64(match.2) ?? 0, countStyle: .memory)
    }
    var roots: [String: Int] = [:]
    for line in leaks.split(separator: "\n") where line.contains("ROOT ") {
      let cleaned = line.replacing(/0x[0-9a-f]+/, with: "").trimmingCharacters(in: .whitespaces)
      roots[cleaned, default: 0] += 1
    }
    let listed = roots.sorted { $0.value > $1.value }.map { "\($0.value) × \($0.key)" }
    return (count, bytes, listed)
  }

  /// footprint 工具每行「Dirty Clean Reclaimable Regions 分类」里的 Dirty 和分类
  private static func categories(in text: String) -> [String: Int] {
    var result: [String: Int] = [:]
    let units: [String: Double] = ["B": 1, "KB": 1024, "MB": 1_048_576, "GB": 1_073_741_824]
    let pattern =
      /^\s*([\d.]+) (B|KB|MB|GB)\s+[\d.]+ (?:B|KB|MB|GB)\s+[\d.]+ (?:B|KB|MB|GB)\s+\d+\s+(.+)$/
    for line in text.split(separator: "\n") {
      guard let match = line.wholeMatch(of: pattern), let value = Double(match.1) else { continue }
      result[String(match.3), default: 0] += Int(value * (units[String(match.2)] ?? 1))
    }
    return result
  }

  private static func footprint() -> Int {
    var info = task_vm_info_data_t()
    var count = mach_msg_type_number_t(
      MemoryLayout<task_vm_info_data_t>.size / MemoryLayout<natural_t>.size)
    let status = withUnsafeMutablePointer(to: &info) {
      $0.withMemoryRebound(to: integer_t.self, capacity: Int(count)) {
        task_info(mach_task_self_, task_flavor_t(TASK_VM_INFO), $0, &count)
      }
    }
    return status == KERN_SUCCESS ? Int(info.phys_footprint) : 0
  }
}

nonisolated private func mb(_ bytes: Int) -> String {
  String(format: "%.1f MB", Double(bytes) / 1_048_576)
}

nonisolated private func signed(_ bytes: Int) -> String {
  (bytes >= 0 ? "+" : "−") + mb(abs(bytes))
}
