// 访达右键「吸附到网格并整理」（2026-12-18，用户问「有没有一键吸附到网格 + 整理」，拍板「全部按推荐」；PLAN §10「访达右键」）：
// 文件夹窗口（图标视图）或桌面的空白处右键，一下做两件事——图标改成吸附到网格（访达 显示 › 排序方式 › 吸附到网格），再按名称从角上
// 排满（显示 › 整理方式 › 名称）；按住 ⌥ 右键是按修改日期（最新的在前）。
// - 走访达的苹果事件（osascript，进程外；同工具栏按钮问访达，要「控制访达」授权，第一次用时系统问）。临时文件夹自检（27.3，
//   2026-12-18）：脚本里的 clean up 不带参数也是按名称排满，做不到菜单里「整理」那种就近对齐（所以拍板改成按名称排满）；开着吸附到
//   网格时用脚本挪图标也不会自动对齐；by 只认 name / kind / modification date / label index（size、index 报 −1703）。
//   不走辅助功能点菜单（要先把那扇窗口抬到前面，桌面做不了），不改 .DS_Store（访达缓存着、自己回写）。
// - 哪个窗口：扩展交过来右键那一刻的鼠标位置（主屏左上角原点，同脚本里窗口的 bounds）。先列访达的窗口，按前后顺序取第一扇
//   包含这个点、对着的文件夹也对得上的；没有而文件夹是桌面 → 桌面（window of desktop）；没有位置（工具栏按钮）→ 最前面那扇对得上的。
//   ponytail: 别的桌面空间里有一扇窗口正好也显示同一个文件夹、又盖着这个点时会认成它；碰上了再看窗口在不在当前空间。
// - 不是图标视图（列表、分栏、画廊；扩展不知道视图，那几种视图里也出这一项）：不动，刘海岛说。
// - 桌面开着「使用叠放」：不动，刘海岛说（访达自己的整理那时也是灰的）。读访达偏好里 DesktopViewSettings 的 GroupBy，只读。
// - 撤销：访达的整理撤不了（编辑菜单只有「撤销移动」），做之前一次读回原来的排列方式和每一项的位置，刘海岛上「撤销」放回去；
//   原来是保持按某种方式排列的，改回那种方式就行。ponytail: 超过 maxUndo 项不给撤销（放回要一项一个事件）；被删、改名了的跳过；
//   桌面上的磁盘图标不在 items 里，位置不放回。

import AppKit

@MainActor enum IconCleanup {
  enum Order: String {
    case name, date
  }

  /// 访达的一扇窗口（列窗口那一步问到的）
  struct Window: Equatable {
    let id: Int
    /// 前后顺序，1 是最前面
    let index: Int
    let collapsed: Bool
    /// 主屏左上角原点
    let bounds: CGRect
    /// 对着的文件夹（POSIX 路径）；最近使用、搜索结果这类不是文件夹的是 nil
    let folder: String?
  }

  /// 整理前的样子（撤销用）：哪一个（窗口 id 或 desktop）、排列方式、每一项的位置
  struct Snapshot: Equatable {
    let target: String
    let arrangement: String
    let positions: [Position]
  }

  struct Position: Equatable {
    let name: String
    let x: Int
    let y: Int
  }

  /// 超过这么多项不给撤销
  static let maxUndo = 500
  nonisolated static let desktopTarget = "desktop"
  nonisolated static let notIconMark = "kitty-not-icon"
  nonisolated static let okMark = "kitty-ok"

  /// 列访达的窗口：一扇一段、NUL 隔开；段里 id、前后顺序、收进程序坞没有、bounds 四个数，最后是文件夹路径（路径里什么字都可能有，放最后）
  static let windowsScript = """
    tell application "Finder"
      set out to {}
      repeat with fw in (get every Finder window)
        set fw to contents of fw
        try
          set b to bounds of fw
          set p to ""
          try
            set p to POSIX path of ((target of fw) as alias)
          end try
          set end of out to ((id of fw) as text) & tab & ((index of fw) as text) & tab & ((collapsed of fw) as text) & tab & ((item 1 of b) as text) & tab & ((item 2 of b) as text) & tab & ((item 3 of b) as text) & tab & ((item 4 of b) as text) & tab & p
        end try
      end repeat
      set AppleScript's text item delimiters to (character id 0)
      return out as text
    end tell
    """

  /// 整理一扇窗口（参数：窗口 id 或 desktop、name / date、撤销的上限）：不是图标视图回 notIconMark；做了回 okMark、原来的排列方式、
  /// 几项，不超过上限时再接每一项的名字和位置，NUL 隔开
  static let cleanupScript = """
    on run argv
      set which to item 1 of argv
      set order to item 2 of argv
      set maxUndo to (item 3 of argv) as integer
      tell application "Finder"
        if which is "\(desktopTarget)" then
          set w to window of desktop
          set n to count of items of desktop
        else
          set w to Finder window id (which as integer)
          set n to count of items of w
        end if
        if current view of w is not icon view then return "\(notIconMark)"
        set out to {"\(okMark)", (arrangement of icon view options of w) as text, n as text}
        if n ≤ maxUndo then
          if which is "\(desktopTarget)" then
            set pairs to {name, desktop position} of every item of desktop
          else
            set pairs to {name, position} of every item of w
          end if
          repeat with i from 1 to count of item 1 of pairs
            set xy to item i of item 2 of pairs
            set end of out to item i of item 1 of pairs
            set end of out to (item 1 of xy) as text
            set end of out to (item 2 of xy) as text
          end repeat
        end if
        set arrangement of icon view options of w to snap to grid
        if order is "date" then
          clean up w by modification date
        else
          clean up w by name
        end if
      end tell
      set AppleScript's text item delimiters to (character id 0)
      return out as text
    end run
    """

  /// 放回去（参数：窗口 id 或 desktop、原来的排列方式，后面每三个是名字、x、y）：原来保持按某种方式排列的改回那种方式；
  /// 别的先改成不排列、一项项放回、原来是吸附到网格再改回去。回放回了几项（改回排列方式的是 -1）。
  /// 变量别叫 back、front 这类：在 tell 访达里是位置关键字（叫 back 时报「Can’t set last insertion point」，自检踩过）
  static let undoScript = """
    on run argv
      set which to item 1 of argv
      set arr to item 2 of argv
      tell application "Finder"
        if which is "\(desktopTarget)" then
          set w to window of desktop
        else
          set w to Finder window id (which as integer)
        end if
        if arr is "arranged by name" then
          set arrangement of icon view options of w to arranged by name
        else if arr is "arranged by modification date" then
          set arrangement of icon view options of w to arranged by modification date
        else if arr is "arranged by creation date" then
          set arrangement of icon view options of w to arranged by creation date
        else if arr is "arranged by size" then
          set arrangement of icon view options of w to arranged by size
        else if arr is "arranged by kind" then
          set arrangement of icon view options of w to arranged by kind
        else if arr is "arranged by label" then
          set arrangement of icon view options of w to arranged by label
        else
          set arrangement of icon view options of w to not arranged
          set moved to 0
          repeat with i from 3 to (count of argv) by 3
            try
              set xy to {(item (i + 1) of argv) as integer, (item (i + 2) of argv) as integer}
              if which is "\(desktopTarget)" then
                set desktop position of item (item i of argv) of desktop to xy
              else
                set position of item (item i of argv) of w to xy
              end if
              set moved to moved + 1
            end try
          end repeat
          if arr is "snap to grid" then set arrangement of icon view options of w to snap to grid
          return moved as text
        end if
      end tell
      return "-1"
    end run
    """

  // MARK: 纯函数

  /// 比路径用的写法：去掉结尾的「/」、预组合、小写（APFS 默认不分大小写；同扩展的 plain）
  nonisolated static func key(_ path: String) -> String {
    FileMoves.plainPath(URL(filePath: path)).precomposedStringWithCanonicalMapping.lowercased()
  }

  /// osascript 的输出按 NUL 拆开，结尾 osascript 自己加的换行去掉
  nonisolated static func fields(_ output: String) -> [String] {
    var text = Substring(output)
    if text.hasSuffix("\n") { text = text.dropLast() }
    return text.isEmpty
      ? [] : text.split(separator: "\0", omittingEmptySubsequences: false).map(String.init)
  }

  /// 列窗口那一步的输出（windowsScript），按前后顺序排好
  nonisolated static func windows(_ output: String) -> [Window] {
    fields(output).compactMap { line in
      let parts = line.split(separator: "\t", maxSplits: 7, omittingEmptySubsequences: false)
        .map(String.init)
      guard parts.count == 8, let id = Int(parts[0]), let index = Int(parts[1]),
        let left = Double(parts[3]), let top = Double(parts[4]), let right = Double(parts[5]),
        let bottom = Double(parts[6])
      else { return nil }
      return Window(
        id: id, index: index, collapsed: parts[2] == "true",
        bounds: CGRect(x: left, y: top, width: right - left, height: bottom - top),
        folder: parts[7].isEmpty ? nil : parts[7])
    }.sorted { $0.index < $1.index }
  }

  /// 整理哪一个：窗口 id 或 desktopTarget；认不出是 nil（见文件头「哪个窗口」）
  nonisolated static func pick(
    _ windows: [Window], folder: String, at point: CGPoint?, desktop: String
  ) -> String? {
    let wanted = key(folder)
    let shown = windows.filter { !$0.collapsed && $0.folder.map(key) == wanted }
    let isDesktop = wanted == key(desktop)
    // 没有位置（工具栏按钮：点在窗口的工具栏上，不会是桌面）：最前面那扇对得上的
    guard let point else {
      return shown.first.map { String($0.id) } ?? (isDesktop ? desktopTarget : nil)
    }
    if let hit = shown.first(where: { $0.bounds.contains(point) }) { return String(hit.id) }
    // 点不在哪扇对得上的窗口里：文件夹是桌面就是右键了桌面，别的退回最前面那扇对得上的
    return isDesktop ? desktopTarget : shown.first.map { String($0.id) }
  }

  /// 整理那一步的输出（cleanupScript）：nil 是认不出；不是图标视图是 .notIcon
  enum Outcome: Equatable {
    case notIcon
    /// 整理了几项；snapshot 是 nil = 太多了，不给撤销
    case done(count: Int, snapshot: Snapshot?)
  }

  nonisolated static func outcome(_ output: String, target: String) -> Outcome? {
    let parts = fields(output)
    if parts == [notIconMark] { return .notIcon }
    guard parts.count >= 3, parts[0] == okMark, let count = Int(parts[2]) else { return nil }
    let rest = parts.dropFirst(3)
    guard rest.count == count * 3 else { return .done(count: count, snapshot: nil) }
    var positions: [Position] = []
    var index = rest.startIndex
    while index < rest.endIndex {
      guard let x = Int(rest[index + 1]), let y = Int(rest[index + 2]) else {
        return .done(count: count, snapshot: nil)
      }
      positions.append(Position(name: rest[index], x: x, y: y))
      index += 3
    }
    return .done(
      count: count, snapshot: Snapshot(target: target, arrangement: parts[1], positions: positions))
  }

  /// 撤销那一步交给 undoScript 的参数
  nonisolated static func undoArguments(_ snapshot: Snapshot) -> [String] {
    [snapshot.target, snapshot.arrangement]
      + snapshot.positions.flatMap { [$0.name, String($0.x), String($0.y)] }
  }

  /// 桌面开着「使用叠放」（访达偏好 DesktopViewSettings 里的 GroupBy 不是 None）
  nonisolated static func stacksOn(_ settings: [String: Any]?) -> Bool {
    guard let group = settings?["GroupBy"] as? String else { return false }
    return !group.isEmpty && group != "None"
  }

  // MARK: 做

  /// 正在做（授权框开着时又点了一下：不问第二遍、不做两遍）
  private static var running = false

  static func run(folder: URL, at point: CGPoint?, order: Order, island: Island?) async {
    guard !running else { return }
    running = true
    defer { running = false }
    guard let listed = await ask(windowsScript, [], island: island) else { return }
    let desktop = FileManager.default.homeDirectoryForCurrentUser.appending(path: "Desktop").path(
      percentEncoded: false)
    guard
      let target = pick(
        windows(listed), folder: folder.path(percentEncoded: false), at: point, desktop: desktop)
    else {
      island?.show("没找到这个文件夹的窗口", detail: "回到访达窗口再右键一次", tone: .warning)
      return
    }
    if target == desktopTarget,
      stacksOn(
        UserDefaults(suiteName: "com.apple.finder")?.dictionary(forKey: "DesktopViewSettings"))
    {
      island?.show("桌面开着「使用叠放」", detail: "叠放时排不了图标：右键桌面关掉「使用叠放」再试", tone: .warning)
      return
    }
    guard
      let output = await ask(
        cleanupScript, [target, order.rawValue, String(maxUndo)], island: island)
    else { return }
    switch outcome(output, target: target) {
    case .notIcon?:
      island?.show("只有图标视图能整理", detail: "在访达里选 显示 › 为图标，再右键一次", tone: .warning)
    case .done(let count, let snapshot)?:
      let title: LocalizedStringResource = order == .date ? "已按修改日期整理" : "已按名称整理"
      guard let snapshot else {
        island?.show(title, detail: "吸附到网格，\(count) 项；太多了，不能撤销")
        return
      }
      island?.show(
        title, detail: "吸附到网格，\(count) 项",
        actions: [Island.Action("撤销") { Task { await undo(snapshot, island: island) } }])
    case nil:
      island?.show("没能整理", detail: "访达没有给出结果，再右键一次", tone: .error)
    }
  }

  static func undo(_ snapshot: Snapshot, island: Island?) async {
    guard let output = await ask(undoScript, undoArguments(snapshot), island: island) else {
      return
    }
    let back = Int(fields(output).first ?? "") ?? 0
    if back < 0 || back == snapshot.positions.count {
      island?.show("已撤销整理")
    } else {
      island?.show(
        "撤销了 \(back) 项", detail: "\(snapshot.positions.count - back) 项不在了或者改了名", tone: .warning)
    }
  }

  /// 跑一段访达脚本：成了给输出；没成在刘海岛上说（没授权带「打开系统设置」，点了取消的不说）、给 nil
  private static func ask(_ script: String, _ arguments: [String], island: Island?) async -> String?
  {
    // 第一次时系统的授权框要等用户点：给足时间（苹果事件自己 2 分钟超时；同 FinderLink.performAskingFinder）
    guard
      let result = try? await Subprocess.run(
        "/usr/bin/osascript", ["-e", script] + arguments, captures: true,
        timeout: .seconds(150))
    else {
      island?.show("没能整理", detail: "访达没有回答", tone: .error)
      return nil
    }
    if result.signaled {
      island?.show("访达一直没有回答", detail: "系统问要不要允许控制访达的话，点允许再试一次", tone: .warning)
      return nil
    }
    guard result.status == 0 else {
      if result.error.contains("-1743") || result.error.contains("-1744") {
        island?.show(
          "没有控制访达的授权",
          detail: "整理图标要它：在 系统设置 › \(Permissions.privacyPane) › 自动化 里打开",
          tone: .warning, actions: [.settings(for: .automation)])
      } else if result.error.contains("-1728") {
        island?.show("那扇窗口已经关了", tone: .warning)
      } else if !result.error.contains("-128") {
        island?.show("没能整理", detail: "\(Island.excerpt(result.error))", tone: .error)
      }
      return nil
    }
    return result.output
  }
}
