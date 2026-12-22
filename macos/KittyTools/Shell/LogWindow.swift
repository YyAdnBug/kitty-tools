// 日志窗口（2026-12-14 日志方案 C1、C2）：设置 › 关于「查看日志」、启动器「查看日志」打开的一扇普通窗口（同截图历史窗口的
// 做法）。读 LogFile 那个目录里的日志文件：顶上选哪一天、哪个功能、只看问题、搜索；中间一行一条（时刻、功能、话），
// 不对劲的标橙、没做成的标红；今天那份开着时每秒接着读新写的（新的一行出现在最底下，没选中东西时跟着滚到底）；
// 选中几行点「拷贝」或 ⌘C 拷走（经 Paster.write）；底下「在访达中显示」「导出诊断包…」。
// 一天最多读后面 maxLines 行（一天上限 20 MB 时也就十几万行，平时几百几千行）。

import AppKit
import SwiftUI

@MainActor @Observable final class LogViewerModel {
  struct Entry: Identifiable, Equatable {
    let id: Int
    let line: LogLine
  }

  /// 一天最多读后面这么多行
  /// ponytail: 超过就只看得到最后这些；真有人一天写满了，再改成按页往前读
  static let maxLines = 20_000

  let file: LogFile
  /// 有日志的日子（文件名里的日期），最新在前
  private(set) var days: [String] = []
  var day = "" { didSet { if day != oldValue { reload() } } }
  /// 只看这个功能（Log.Channel.area）；空 = 全部
  var area = ""
  var problemsOnly = false
  var query = ""
  var selection: Set<Int> = []
  private(set) var entries: [Entry] = []
  /// 底下「导出诊断包…」（AppDelegate 接）
  @ObservationIgnored var exportDiagnostics: () -> Void = {}
  @ObservationIgnored private var offset: UInt64 = 0
  @ObservationIgnored private var nextID = 0
  @ObservationIgnored private var timer: Timer?

  init(file: LogFile = .shared) { self.file = file }

  /// 这一天里出现过的功能（选单里只列它们）
  var areas: [String] { Array(Set(entries.map(\.line.area))).sorted() }

  var shown: [Entry] {
    Self.filter(entries, area: area, problemsOnly: problemsOnly, query: query)
  }

  /// 按功能、只看问题、搜索筛（纯函数）：搜索不分大小写，查功能和话
  static func filter(_ entries: [Entry], area: String, problemsOnly: Bool, query: String)
    -> [Entry]
  {
    let words = query.trimmingCharacters(in: .whitespaces)
    return entries.filter { entry in
      (area.isEmpty || entry.line.area == area)
        && (!problemsOnly || entry.line.level != .info)
        && (words.isEmpty || entry.line.message.localizedStandardContains(words)
          || entry.line.area.localizedStandardContains(words))
    }
  }

  /// 选单里功能的名字：功能、插件用设置页的名字，外壳那几块另起
  static func areaTitle(_ area: String) -> String {
    if let feature = Feature(rawValue: area) { return feature.title }
    return switch area {
    case "app": String(localized: "通用")
    case "hotkeys": String(localized: "快捷键")
    case "storage": String(localized: "数据与备份")
    case "sync": String(localized: "同步")
    case "update": String(localized: "应用内更新")
    case "links": String(localized: "外部调用")
    default: area
    }
  }

  /// 打开窗口时：列日子、读最新那天，之后每秒接着读
  func start() {
    days = file.files().compactMap { LogFile.day(of: $0.name) }.reversed()
    if day.isEmpty || !days.contains(day) { day = days.first ?? "" } else { reload() }
    timer?.invalidate()
    timer = Timer.scheduledTimer(withTimeInterval: 1, repeats: true) { [weak self] _ in
      MainActor.assumeIsolated { self?.tick() }
    }
  }

  func stop() {
    timer?.invalidate()
    timer = nil
  }

  /// 每秒：换日了把新的一天加进来；看的是最新那天就接着读
  private func tick() {
    let latest = file.files().compactMap { LogFile.day(of: $0.name) }.last
    if let latest, latest != days.first {
      let following = day == days.first
      days.insert(latest, at: 0)
      if following { day = latest }
    }
    if day == days.first { read() }
  }

  private func reload() {
    entries = []
    selection = []
    offset = 0
    read()
  }

  /// 从上次读到的地方接着读到最后一个换行（写到一半的那行下一次再读）
  private func read() {
    guard !day.isEmpty,
      let handle = try? FileHandle(forReadingFrom: file.directory.appending(path: "\(day).log"))
    else { return }
    defer { try? handle.close() }
    // 第一次读很大的一天：只读后面那段（一行按 200 字节估）
    if offset == 0, let size = try? handle.seekToEnd(), size > UInt64(Self.maxLines * 200) {
      offset = size - UInt64(Self.maxLines * 200)
    }
    guard (try? handle.seek(toOffset: offset)) != nil, let data = try? handle.readToEnd(),
      let end = data.lastIndex(of: 0x0A)
    else { return }
    offset += UInt64(data.distance(from: data.startIndex, to: end) + 1)
    let added = String(decoding: data[...end], as: UTF8.self).split(separator: "\n")
      .compactMap(LogLine.init(parsing:))
      .map { line in
        defer { nextID += 1 }
        return Entry(id: nextID, line: line)
      }
    guard !added.isEmpty else { return }
    entries += added
    if entries.count > Self.maxLines { entries.removeFirst(entries.count - Self.maxLines) }
  }

  /// 选中的几行（按时间先后）拷进剪贴板
  func copySelection() {
    let text = entries.filter { selection.contains($0.id) }.map(\.line.text)
    guard !text.isEmpty else { return }
    Paster.write(string: text.joined(separator: "\n"), record: true)
  }

  func reveal() {
    let today = file.directory.appending(path: "\(day).log")
    if FileManager.default.fileExists(atPath: today.path) {
      NSWorkspace.shared.activateFileViewerSelecting([today])
    } else {
      NSWorkspace.shared.open(file.directory)
    }
  }
}

struct LogView: View {
  @Bindable var model: LogViewerModel

  var body: some View {
    VStack(spacing: 0) {
      HStack(spacing: 10) {
        if !model.days.isEmpty {
          Picker("日期", selection: $model.day) {
            ForEach(model.days, id: \.self) { Text(verbatim: $0).tag($0) }
          }
          .labelsHidden().fixedSize()
        }
        Picker("功能", selection: $model.area) {
          Text("全部功能").tag("")
          ForEach(model.areas, id: \.self) { Text(LogViewerModel.areaTitle($0)).tag($0) }
        }
        .labelsHidden().fixedSize()
        Toggle("只看问题", isOn: $model.problemsOnly)
        Spacer(minLength: 8)
        TextField("搜索", text: $model.query)
          .textFieldStyle(.roundedBorder)
          .frame(maxWidth: 220)
      }
      .padding(.horizontal, 12)
      .padding(.vertical, 10)
      Hairline()
      let shown = model.shown
      if shown.isEmpty {
        EmptyState(
          symbol: "doc.text.magnifyingglass",
          title: model.entries.isEmpty ? "这一天没有日志" : "没有符合的行"
        ) { EmptyView() }
      } else {
        ScrollViewReader { proxy in
          List(shown, selection: $model.selection) { entry in
            LogRow(line: entry.line).id(entry.id)
          }
          .listStyle(.plain)
          .onAppear { proxy.scrollTo(shown.last?.id, anchor: .bottom) }
          // 新的一行来了、没在看别的（没选中东西）：跟着滚到底
          .onChange(of: shown.last?.id) { _, last in
            if model.selection.isEmpty { proxy.scrollTo(last, anchor: .bottom) }
          }
        }
      }
      Hairline()
      HStack(spacing: 12) {
        Text("\(shown.count) 行").foregroundStyle(.secondary)
        Spacer()
        Button("拷贝") { model.copySelection() }
          .keyboardShortcut("c")
          .disabled(model.selection.isEmpty)
        Button("在访达中显示") { model.reveal() }
        Button("导出诊断包…") { model.exportDiagnostics() }
      }
      .font(.system(size: Style.FontSize.caption))
      .padding(.horizontal, 12)
      .frame(height: 36)
    }
    .frame(minWidth: 640, minHeight: 360)
  }
}

/// 一行：时刻（只要时分秒毫秒，日子在顶上）、功能、话；不对劲的橙、没做成的红（报错的语义色，不是危险色）
private struct LogRow: View {
  let line: LogLine

  var body: some View {
    HStack(alignment: .firstTextBaseline, spacing: 10) {
      Text(verbatim: String(line.stamp.dropFirst(11)))
        .font(.system(size: Style.FontSize.caption, design: .monospaced))
        .foregroundStyle(.secondary)
      Text(LogViewerModel.areaTitle(line.area))
        .font(.system(size: Style.FontSize.caption))
        .foregroundStyle(Style.metaText)
        .frame(width: 76, alignment: .leading)
        .lineLimit(1)
        .truncationMode(.tail)
      Text(verbatim: line.message)
        .font(.system(size: Style.FontSize.caption))
        .foregroundStyle(color)
        .textSelection(.enabled)
    }
    .accessibilityElement(children: .combine)
  }

  private var color: Color {
    switch line.level {
    case .info: .primary
    case .warning: Color(nsColor: .systemOrange)
    case .error: Color(nsColor: .systemRed)
    }
  }
}

@MainActor final class LogWindow: NSObject, NSWindowDelegate {
  let window: NSWindow
  let model: LogViewerModel
  var onClose: () -> Void = {}

  init(model: LogViewerModel) {
    self.model = model
    window = NSWindow(contentViewController: .windowContent(LogView(model: model)))
    window.title = String(localized: "日志")
    window.styleMask = [.titled, .closable, .miniaturizable, .resizable]
    window.isReleasedWhenClosed = false
    window.collectionBehavior = [.fullScreenAuxiliary]
    window.setContentSize(NSSize(width: 860, height: 560))
    window.contentMinSize = NSSize(width: 640, height: 360)
    super.init()
    window.delegate = self
    if !window.setFrameUsingName("LogWindow") { window.center() }
    window.setFrameAutosaveName("LogWindow")
  }

  /// 显示并激活（同截图历史窗口）
  func show() {
    model.start()
    NSApp.setActivationPolicy(.regular)
    window.makeKeyAndOrderFront(nil)
    NSApp.activate()
    if !NSApp.isActive { NSApp.activate(ignoringOtherApps: true) }
  }

  func windowWillClose(_ notification: Notification) {
    model.stop()
    NSApp.leaveDockIfNoWindows(closing: window)
    onClose()
  }
}
