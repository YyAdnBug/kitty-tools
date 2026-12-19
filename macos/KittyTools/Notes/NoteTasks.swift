// 便签里的任务和列表（PLAN §10「便签」第 5 批，第 8 批五种状态）：全是纯函数，编辑器（NoteTextView）只管调，单测 NoteTasksTests 锁住。
// - 存储（已定）：正文里任务就是行首的五个方框之一（前面可以有空格 / Tab 缩进）：
//   ☐ 待办、◧ 进行中、▣ 紧急、☑ 完成、☒ 取消。方框后面得是一个空格或者行尾（「☐abc」不算），行中间的方框不算。
//   无序列表项是「- 」「* 」「+ 」开头，有序的是「1. 」「1) 」。
// - 改字的几件事都写成「这一行（或选区碰到的那几行）+ 光标在哪 → 换哪几段、换成什么、换完选区在哪」（Change），
//   位置都是 UTF-16 的、相对给进来的那段文字的开头：⌘T 切换（toggle）、改状态（state）、回车续行和空项退出（newline）、
//   Tab / ⇧Tab 缩进（indent）、打出「- [ ]」再按空格的自动转换（shorthand）。
// - 和 Markdown 互转（第 8 批的导出导入用）：「☐ 」↔「- [ ] 」、「◧ 」↔「- [/] 」、「▣ 」↔「- [!] 」、
//   「☑ 」↔「- [x] 」、「☒ 」↔「- [-] 」，缩进和换行符原样；代码块里的行不换（块里的方框只是字）。
// - 任务进度（做完几条 / 共几条）：做完 = 完成，共 = 除了取消的全部；只有取消的没有进度。列表行和预览卡上显示。
// 交互借自 Noty（MIT；只借思路，一行代码都不拷）；不照它的两处：⌘T 不是三态循环，就是「普通行 ↔ 任务」；
// 方框后面要跟空格才算任务。
//
// 五种状态（2026-10-17 第 8 批，拍板 B）：
//   待办 ☐ U+2610、进行中 ◧ U+25E7、紧急 ▣ U+25A3、完成 ☑ U+2611、取消 ☒ U+2612。
//   完成 / 取消算「关掉了」（内容划线变淡）；除了取消都算「进度」。点方框：待办 / 进行中 / 紧急 → 完成，
//   完成 / 取消 → 待办；右键点方框只弹这五种；正文菜单的「任务状态」作用于选区碰到的每一行。
// 紧急是红的（NoteStyles 出颜色）；进行中是半实心、紧急是方框里一个实心小方块，不只靠颜色分（色弱的人看形状）。

import Foundation

nonisolated enum NoteTasks {
  /// 五种状态
  enum State: Int, CaseIterable, Sendable {
    case todo, doing, urgent, done, cancelled

    /// 存进正文的那个字
    var character: Character {
      switch self {
      case .todo: "☐"
      case .doing: "◧"
      case .urgent: "▣"
      case .done: "☑"
      case .cancelled: "☒"
      }
    }

    /// 菜单、旁白里的名字
    var title: String {
      switch self {
      case .todo: String(localized: "待办")
      case .doing: String(localized: "进行中")
      case .urgent: String(localized: "紧急")
      case .done: String(localized: "task.done", defaultValue: "完成", comment: "便签任务的状态：做完了")
      case .cancelled:
        String(localized: "task.cancelled", defaultValue: "取消", comment: "便签任务的状态：不做了")
      }
    }

    /// Markdown 的方括号里那个字（导出 / 导入时换）
    var markdown: String {
      switch self {
      case .todo: " "
      case .doing: "/"
      case .urgent: "!"
      case .done: "x"
      case .cancelled: "-"
      }
    }

    /// 算不算关掉了：完成 / 取消（内容划线、变淡）
    var isClosed: Bool { self == .done || self == .cancelled }

    /// 算不算进度：除了取消都算
    var countsAsProgress: Bool { self != .cancelled }

    init?(character: Character) {
      guard let found = Self.allCases.first(where: { $0.character == character }) else {
        return nil
      }
      self = found
    }

    /// Markdown 方括号里那个字 → 状态（大小写都认 x）
    init?(markdown: Character) {
      let unit = String(markdown).lowercased()
      guard let found = Self.allCases.first(where: { $0.markdown == unit }) else { return nil }
      self = found
    }
  }

  private static let space: UInt16 = 0x20
  private static let tab: UInt16 = 0x09

  /// 行首（缩进之后）的列表标记是哪种
  enum Lead: Equatable, Sendable {
    case task(State)
    /// 无序：- * +
    case bullet(Character)
    /// 有序：数字和它后面的「.」或「)」
    case ordered(Int, Character)
  }

  /// 一行开头的列表标记（位置是 UTF-16 的、相对行首）
  struct Prefix: Equatable, Sendable {
    /// 缩进多长（空格 / Tab）
    var indent: Int
    var lead: Lead
    /// 标记本身多长（方框和无序符号是 1，「12.」是 3）
    var markerLength: Int
    /// 标记后面跟没跟着那个空格（方框在行尾时可以没有）
    var hasSpace: Bool

    /// 标记（连后面的空格）到哪为止 = 内容从哪开始
    var contentStart: Int { indent + markerLength + (hasSpace ? 1 : 0) }
  }

  /// 一处替换
  struct Replacement: Equatable, Sendable {
    var range: NSRange
    var text: String
  }

  /// 一次改动：若干处替换（从前到后、互不相交，位置都是改之前的）和改完之后的选区
  struct Change: Equatable, Sendable {
    var replacements: [Replacement]
    var selection: NSRange
  }

  // MARK: 认标记

  /// 这一行（不含行尾的换行）开头的列表标记；不是列表行给 nil
  static func prefix(of line: String) -> Prefix? { prefix(of: Array(line.utf16)) }

  /// 同上，给已经拆成 UTF-16 的一行（样式那边一行只拆一次）
  static func prefix(of units: [UInt16]) -> Prefix? {
    let indent = units.prefix { $0 == space || $0 == tab }.count
    guard indent < units.count else { return nil }
    let first = units[indent]
    let follower = indent + 1 < units.count ? units[indent + 1] : nil
    if let scalar = UnicodeScalar(first), let state = State(character: Character(scalar)) {
      // 方框后面是空格或行尾才算（「☐abc」是别处贴来的符号，不当任务）
      guard follower == nil || follower == space else { return nil }
      return Prefix(
        indent: indent, lead: .task(state), markerLength: 1, hasSpace: follower != nil)
    }
    // - * +
    if first == 0x2D || first == 0x2A || first == 0x2B {
      guard follower == space else { return nil }
      return Prefix(
        indent: indent, lead: .bullet(Character(UnicodeScalar(UInt8(first)))), markerLength: 1,
        hasSpace: true)
    }
    // 有序：最多 9 位数字（再长不是序号，也免得溢出），后面「.」或「)」，再一个空格
    let digits = units[indent...].prefix { (0x30...0x39).contains($0) }
    let end = indent + digits.count
    guard (1...9).contains(digits.count), end + 1 < units.count, units[end + 1] == space,
      units[end] == 0x2E || units[end] == 0x29
    else { return nil }
    let number = digits.reduce(0) { $0 * 10 + Int($1 - 0x30) }
    return Prefix(
      indent: indent, lead: .ordered(number, Character(UnicodeScalar(UInt8(units[end])))),
      markerLength: digits.count + 1, hasSpace: true)
  }

  /// 这一行是任务的话，方框那个字在第几个位置（UTF-16，相对行首；点方框、画方框用）；不是任务给 nil
  static func box(in line: String) -> Int? {
    guard let prefix = prefix(of: line), case .task = prefix.lead else { return nil }
    return prefix.indent
  }

  /// 这一行的任务是什么状态（不是任务给 nil）
  static func state(of line: String) -> State? {
    guard let prefix = prefix(of: line), case .task(let state) = prefix.lead else { return nil }
    return state
  }

  /// 点方框：待办 / 进行中 / 紧急 → 完成；完成 / 取消 → 待办（一步撤销，光标不动）
  static func flipped(_ box: Character) -> Character {
    guard let state = State(character: box) else { return box }
    return (state.isClosed ? State.todo : State.done).character
  }

  // MARK: ⌘T 和「任务状态」

  /// ⌘T：block 是选区碰到的那几行（不含最后一行的换行），selection 相对 block 的开头。
  /// 都已经是任务（五种都算）→ 都去掉标记；否则把还不是任务的变成待办：保留缩进，原来是「- 」「* 」「+ 」开头的无序列表项
  /// 就把那个符号换成 ☐，别的在缩进后面加「☐ 」。选了好几行时空行不算数、也不动（同编辑器里「注释 / 取消注释」的做法）；
  /// 只有一行时空行也变成任务（先按 ⌘T 再打字）。没有可改的给 nil
  static func toggle(_ block: String, selection: NSRange) -> Change? {
    let lines = linesInBlock(block)
    let candidates =
      lines.count == 1
      ? lines : lines.filter { !$0.units.allSatisfy { $0 == space || $0 == tab } }
    guard !candidates.isEmpty else { return nil }
    let prefixes = candidates.map { prefix(of: $0.units) }
    let allTasks = prefixes.allSatisfy { prefix in
      if case .task = prefix?.lead { return true }
      return false
    }
    var replacements: [Replacement] = []
    for (line, prefix) in zip(candidates, prefixes) {
      if allTasks, let prefix {
        replacements.append(
          Replacement(
            range: NSRange(
              location: line.start + prefix.indent, length: prefix.contentStart - prefix.indent),
            text: ""))
      } else if case .task = prefix?.lead {
        continue
      } else if let prefix, case .bullet = prefix.lead {
        replacements.append(
          Replacement(
            range: NSRange(location: line.start + prefix.indent, length: 1),
            text: String(State.todo.character)))
      } else {
        let indent = line.units.prefix { $0 == space || $0 == tab }.count
        replacements.append(
          Replacement(
            range: NSRange(location: line.start + indent, length: 0),
            text: "\(State.todo.character) "))
      }
    }
    guard !replacements.isEmpty else { return nil }
    return Change(replacements: replacements, selection: mapped(selection, through: replacements))
  }

  /// 右键菜单「任务状态 ›」：把选区碰到的每一行改成 state。已经是这种状态的跳过；不是任务的变成这种状态的任务
  /// （保留缩进，- * + 的符号换掉，别的在缩进后面加方框；选了好几行时空行不动，只有一行时空行也变成任务）。
  /// 一行都不用改时给 nil（编辑器响一声）。代码块由编辑器先挡掉
  static func setState(_ state: State, in block: String, selection: NSRange) -> Change? {
    let lines = linesInBlock(block)
    let candidates =
      lines.count == 1
      ? lines : lines.filter { !$0.units.allSatisfy { $0 == space || $0 == tab } }
    guard !candidates.isEmpty else { return nil }
    var replacements: [Replacement] = []
    for line in candidates {
      let prefix = prefix(of: line.units)
      if case .task(let current) = prefix?.lead {
        guard current != state else { continue }
        replacements.append(
          Replacement(
            range: NSRange(location: line.start + (prefix?.indent ?? 0), length: 1),
            text: String(state.character)))
      } else if let prefix, case .bullet = prefix.lead {
        replacements.append(
          Replacement(
            range: NSRange(location: line.start + prefix.indent, length: 1),
            text: String(state.character)))
      } else {
        let indent = prefix?.indent ?? line.units.prefix { $0 == space || $0 == tab }.count
        replacements.append(
          Replacement(
            range: NSRange(location: line.start + indent, length: 0),
            text: "\(state.character) "))
      }
    }
    guard !replacements.isEmpty else { return nil }
    return Change(replacements: replacements, selection: mapped(selection, through: replacements))
  }

  /// 选区碰到的每一行是任务的话，都是同一种状态时给那种（菜单里打勾）；没有任务、或不一样给 nil
  static func state(in block: String, selection: NSRange) -> State? {
    let text = block as NSString
    var found: State?
    var location = 0
    while location < text.length {
      var (start, end, contentsEnd) = (0, 0, 0)
      text.getLineStart(
        &start, end: &end, contentsEnd: &contentsEnd,
        for: NSRange(location: location, length: 0))
      let lineRange = NSRange(location: start, length: contentsEnd - start)
      let touched =
        selection.length == 0
        ? NSLocationInRange(selection.location, lineRange)
          || selection.location == NSMaxRange(lineRange)
        : NSIntersectionRange(lineRange, selection).length > 0
      if touched {
        let line = text.substring(with: lineRange)
        if let state = Self.state(of: line) {
          if let found, found != state { return nil }
          found = state
        }
      }
      location = max(end, location + 1)
    }
    return found
  }

  /// 选区的改动挪到哪：在某一处替换后面的往后 / 往前让，落在被换掉的那一段里面的收到那一段的新末尾。
  /// 光标（长度 0）正好停在插入点上时挪到插进去的字后面；一段选区的开头停在插入点上时不挪（选区照旧盖着整行）
  static func mapped(_ selection: NSRange, through replacements: [Replacement]) -> NSRange {
    let start = mappedPosition(
      selection.location, through: replacements, staysBeforeInsertion: selection.length > 0)
    let end = mappedPosition(
      NSMaxRange(selection), through: replacements, staysBeforeInsertion: false)
    return NSRange(location: start, length: max(end - start, 0))
  }

  /// 一个位置经过这些替换之后在哪。staysBeforeInsertion：正好停在插入点上时不往后挪（一段选区的开头、结尾用）
  static func mappedPosition(
    _ position: Int, through replacements: [Replacement], staysBeforeInsertion: Bool
  ) -> Int {
    var shift = 0
    for replacement in replacements {
      let range = replacement.range
      let added = (replacement.text as NSString).length
      if position > NSMaxRange(range)
        || (position == NSMaxRange(range) && (range.length > 0 || !staysBeforeInsertion))
      {
        shift += added - range.length
      } else if position > range.location {
        // 落在被换掉的那一段里面
        return range.location + shift + added
      } else {
        break
      }
    }
    return position + shift
  }

  // MARK: 回车、Tab、自动转换

  /// 回车（没有选区时）：line 是光标所在行（不含行尾的换行），caret 是光标在这一行里的位置。
  /// 列表行、任务行：下一行自动带同样的标记（任务一律是「☐ 」，无序是同一个符号，有序是下一个数字），保留缩进；
  /// 空的列表项 / 空任务（任何状态）：去掉这一行的标记（留着缩进），退出列表。不是列表行、光标还在标记前面：nil = 照常换行
  static func newline(in line: String, caret: Int) -> Change? {
    let units = Array(line.utf16)
    guard let prefix = prefix(of: units), caret >= prefix.contentStart, caret <= units.count
    else { return nil }
    guard units[prefix.contentStart...].contains(where: { $0 != space && $0 != tab }) else {
      return Change(
        replacements: [
          Replacement(
            range: NSRange(location: prefix.indent, length: units.count - prefix.indent), text: "")
        ], selection: NSRange(location: prefix.indent, length: 0))
    }
    let marker: String
    switch prefix.lead {
    case .task: marker = "\(State.todo.character) "
    case .bullet(let bullet): marker = "\(bullet) "
    case .ordered(let number, let delimiter):
      // 带前导零的（「01.」）续出来的也补零（C6 评审）
      let digits = prefix.markerLength - 1
      let next = String(number + 1)
      let zeros = digits > String(number).count ? max(digits - next.count, 0) : 0
      marker = String(repeating: "0", count: zeros) + next + "\(delimiter) "
    }
    let inserted = "\n" + String(decoding: units[..<prefix.indent], as: UTF16.self) + marker
    return Change(
      replacements: [Replacement(range: NSRange(location: caret, length: 0), text: inserted)],
      selection: NSRange(location: caret + (inserted as NSString).length, length: 0))
  }

  /// 缩进一级是几个空格
  static let indentWidth = 2

  /// Tab / ⇧Tab（没有选区时）：列表行、任务行缩进 / 退回一级（2 个空格；退的时候行首是 Tab 就退那一个 Tab）。
  /// 不是列表行：nil = 照常（Tab 是制表符）。列表行已经没有缩进可退时给一个空的改动（这一下吞掉，不做事）
  static func indent(_ line: String, caret: Int, outdent: Bool) -> Change? {
    let units = Array(line.utf16)
    guard prefix(of: units) != nil else { return nil }
    guard outdent else {
      return Change(
        replacements: [
          Replacement(
            range: NSRange(location: 0, length: 0),
            text: String(repeating: " ", count: indentWidth))
        ], selection: NSRange(location: caret + indentWidth, length: 0))
    }
    let removed =
      units.first == tab ? 1 : min(units.prefix { $0 == space }.count, indentWidth)
    guard removed > 0 else {
      return Change(replacements: [], selection: NSRange(location: caret, length: 0))
    }
    return Change(
      replacements: [Replacement(range: NSRange(location: 0, length: removed), text: "")],
      selection: NSRange(location: max(caret - removed, 0), length: 0))
  }

  /// 打字自动转换：行首（缩进之后）已经是「- [ ]」（或「* [ ]」「+ [ ]」，方括号里是 /、!、x、- 就是别的状态）、
  /// 光标紧跟在后面，这时按下空格——不插那个空格，把这五个字换成对应的方框 + 空格（一步撤销，⌘Z 退回「- [ ]」）。
  /// line 是按空格之前的这一行，caret 是光标的位置；不是这种情况给 nil
  static func shorthand(in line: String, caret: Int) -> Change? {
    let units = Array(line.utf16)
    let indent = units.prefix { $0 == space || $0 == tab }.count
    guard caret == indent + 5, units.count >= caret else { return nil }
    let typed = String(decoding: units[indent..<caret], as: UTF16.self)
    guard let bullet = typed.first, "-*+".contains(bullet), typed.dropFirst().hasPrefix(" ["),
      typed.hasSuffix("]")
    else { return nil }
    let mark = typed.dropFirst(3).first ?? " "
    guard let state = State(markdown: mark) else { return nil }
    return Change(
      replacements: [
        Replacement(
          range: NSRange(location: indent, length: 5), text: "\(state.character) ")
      ], selection: NSRange(location: indent + 2, length: 0))
  }

  // MARK: 和 Markdown 互转

  /// 正文 → Markdown：任务行的方框换成「- [ ]」「- [/]」「- [!]」「- [x]」「- [-]」，缩进、后面的字、换行符原样。
  /// **代码块里的行不换**（块里的方框只是字）：照 NoteMarkdown.codeBlocks 认，围栏行和块里的行都跳过
  static func markdown(from body: String) -> String {
    let blocks = codeBlocks(in: body)
    return mapLines(of: body, blocks: blocks) { line, _ in
      guard let prefix = prefix(of: line), case .task(let state) = prefix.lead else {
        return nil
      }
      return Replacement(
        range: NSRange(location: prefix.indent, length: 1), text: "- [\(state.markdown)]")
    }
  }

  /// Markdown → 正文：行首（缩进之后）的「- [ ]」「- [/]」「- [!]」「- [x]」「- [-]」（`*` `+` 开头也算）换成方框；
  /// 后面得是空格或行尾。代码块里的行不换。正文 → Markdown → 正文往返不变（正文里原样写着「- [ ] 」的行除外：
  /// Markdown 里它本来就是任务）
  static func body(fromMarkdown markdown: String) -> String {
    let blocks = codeBlocks(in: markdown)
    return mapLines(of: markdown, blocks: blocks) { line, _ in
      let units = Array(line.utf16)
      let indent = units.prefix { $0 == space || $0 == tab }.count
      guard units.count >= indent + 5, units.count == indent + 5 || units[indent + 5] == space
      else { return nil }
      let typed = String(decoding: units[indent..<(indent + 5)], as: UTF16.self)
      guard let bullet = typed.first, "-*+".contains(bullet), typed.dropFirst().hasPrefix(" ["),
        typed.hasSuffix("]"), let mark = typed.dropFirst(3).first,
        let state = State(markdown: mark)
      else { return nil }
      return Replacement(
        range: NSRange(location: indent, length: 5), text: String(state.character))
    }
  }

  /// 正文里认出来的代码块（只在真的可能有围栏时才整篇认一遍：绝大多数便签没有代码块）
  private static func codeBlocks(in text: String) -> [NoteMarkdown.CodeBlock] {
    guard text.contains("```") || text.contains("~~~") else { return [] }
    return NoteMarkdown.codeBlocks(in: text as NSString)
  }

  /// 一行一行过（换行符原样留着）：change 给这一行里要换的那一段，nil = 这一行不动。代码块里的行（围栏行、块里的行）
  /// 一律不动
  private static func mapLines(
    of text: String, blocks: [NoteMarkdown.CodeBlock],
    _ change: (String, Int) -> Replacement?
  ) -> String {
    let source = text as NSString
    let result = NSMutableString(capacity: source.length)
    var location = 0
    while location < source.length {
      var (start, end, contentsEnd) = (0, 0, 0)
      source.getLineStart(
        &start, end: &end, contentsEnd: &contentsEnd,
        for: NSRange(location: location, length: 0))
      let line = NSMutableString(
        string: source.substring(with: NSRange(location: start, length: contentsEnd - start)))
      if NoteMarkdown.role(at: start, in: blocks) == nil,
        let replacement = change(line as String, start)
      {
        line.replaceCharacters(in: replacement.range, with: replacement.text)
      }
      result.append(line as String)
      result.append(
        source.substring(with: NSRange(location: contentsEnd, length: end - contentsEnd)))
      location = end
    }
    return result as String
  }

  /// 把 block 拆成行（每行的 start 相对 block 的开头；不含行尾的换行；block 以换行结尾时后面的空行也算一行）
  private static func linesInBlock(_ block: String) -> [(start: Int, units: [UInt16])] {
    let text = block as NSString
    var lines: [(start: Int, units: [UInt16])] = []
    var location = 0
    repeat {
      var (start, end, contentsEnd) = (0, 0, 0)
      text.getLineStart(
        &start, end: &end, contentsEnd: &contentsEnd,
        for: NSRange(location: location, length: 0))
      let line = text.substring(with: NSRange(location: start, length: contentsEnd - start))
      lines.append((start, Array(line.utf16)))
      if end == text.length, contentsEnd < end { lines.append((end, [])) }
      location = end
    } while location < text.length
    return lines
  }

  // MARK: 进度

  /// 任务做完几条 / 共几条；一条都不算（没有任务、只有取消的）是 nil。口径同 prefix(of:)：行首（缩进之后）的方框，
  /// 后面是空格或行尾；**代码块里的行不算**（块里的方框只是字）
  /// 第四轮体检 F4⑤：1 MB 的正文原来一次约 60 ms（每取一行都要换算下标、每行拷一份）——没有代码块、只用 \n 换行的
  /// （几乎都是）按 UTF-8 一遍过（quickProgress）；别的整篇拷成 UTF-16 一次，行首只看缩进后面那一个字是不是方框，
  /// 是了才认。两条路和 state(of:) 同一个口径（单测对过）
  static func progress(in body: String) -> (done: Int, total: Int)? {
    if let quick = quickProgress(body) { return quick.total > 0 ? quick : nil }
    let text = NSString(string: body)
    let blocks =
      body.contains("```") || body.contains("~~~") ? NoteMarkdown.codeBlocks(in: text) : []
    var (finished, total) = (0, 0)
    var location = 0
    while location < text.length {
      var (start, end, contentsEnd) = (0, 0, 0)
      text.getLineStart(
        &start, end: &end, contentsEnd: &contentsEnd,
        for: NSRange(location: location, length: 0))
      var box = start
      while box < contentsEnd, case let unit = text.character(at: box), unit == space || unit == tab
      {
        box += 1
      }
      if box < contentsEnd, box + 1 == contentsEnd || text.character(at: box + 1) == space,
        let scalar = UnicodeScalar(text.character(at: box)),
        let state = State(character: Character(scalar)), state.countsAsProgress,
        NoteMarkdown.role(at: start, in: blocks) == nil
      {
        total += 1
        if state == .done { finished += 1 }
      }
      location = max(end, location + 1)
    }
    return total > 0 ? (finished, total) : nil
  }

  /// progress 的快路径：按 UTF-8 一行一行看行首（缩进是空格、tab，后面三个字节是不是五种方框之一，方框后面是空格或行尾）。
  /// 碰到可能是代码块围栏的（连着三个 ` 或 ~）、\n 之外的换行（\r、U+0085、U+2028、U+2029）就给 nil：那些交给
  /// NSString 那条路（代码块里的行不算、换行的认法跟着系统）
  private static func quickProgress(_ body: String) -> (done: Int, total: Int)? {
    var body = body
    return body.withUTF8 { bytes -> (done: Int, total: Int)? in
      var (finished, total) = (0, 0)
      var index = 0
      var lineStart = true
      var run: (byte: UInt8, count: Int) = (0, 0)
      while index < bytes.count {
        let byte = bytes[index]
        if byte == 0x60 || byte == 0x7E {
          run = run.byte == byte ? (byte, run.count + 1) : (byte, 1)
          if run.count >= 3 { return nil }
        } else {
          run = (0, 0)
        }
        switch byte {
        case 0x0D: return nil
        case 0xC2 where index + 1 < bytes.count && bytes[index + 1] == 0x85: return nil
        case 0xE2
        where index + 2 < bytes.count && bytes[index + 1] == 0x80
          && (bytes[index + 2] == 0xA8 || bytes[index + 2] == 0xA9):
          return nil
        default: break
        }
        if lineStart {
          lineStart = false
          var box = index
          while box < bytes.count, bytes[box] == 0x20 || bytes[box] == 0x09 { box += 1 }
          if box + 2 < bytes.count, bytes[box] == 0xE2,
            let state = boxState(bytes[box + 1], bytes[box + 2]),
            box + 3 == bytes.count || bytes[box + 3] == 0x20 || bytes[box + 3] == 0x0A
          {
            if state.countsAsProgress { total += 1 }
            if state == .done { finished += 1 }
          }
        }
        if byte == 0x0A { lineStart = true }
        index += 1
      }
      return (finished, total)
    }
  }

  // MARK: 有序列表跟上编号（2026-12-17 全局优化 C6）

  /// 把 text（改之前的正文）里的 range 换成 string 之后，有序列表要跟着改的编号：只换数字，位置相对**改之后**的正文，
  /// 都不在换进来的字前面、也不和它重叠（光标在换进来的字后面）。没有要改的给 []。思路参考 Noty 1.10（MIT；只借思路，代码自己写）。规矩：
  /// - 只在改动动了列表的结构时才算：跨了行（换掉的那段或换进来的字里有换行），或者碰到的那一行的序号（是不是有序项、缩进、
  ///   数字）变了；只在一行的内容里打字、删字不算——不然一个本来就编得不连续的列表，在里面随便打个字整列都被改掉
  /// - 一组（同右键「格式 › 有序列表」：同一缩进算一组）：同一缩进的有序项，中间夹着缩进更深的行（子列表、续写的段落）不断开；
  ///   空行、缩进不比它深的别的行（段落、无序项、任务）断开；缩进更浅的有序项断开更深的组（下一项底下的子列表从自己的编号起）
  /// - 改动后面、同一组里的项接着前一项往下编，**只编这次改动碰到的那几个缩进层**（改之前碰到的行、改之后碰到的行里有序项的
  ///   缩进）：没碰过的子列表（故意从 5 起、跳着编的）原样留着。改动碰到的行里，**序号是这次打的**（改动碰到了「数字. 」
  ///   那一段：手打的、回车续出来的、粘进来的）照用；只是挪了缩进、删掉了前面几行的那几行同样接着前一项编。前面没有同组的项时，
  ///   接着改之前碰到的行里这个缩进的第一项的编号（删掉开头的「1.」那一行，下面的「2.」变「1.」；每个缩进只用一次；改动后面
  ///   碰到更浅的有序项、不比它深的别的行就作废——那已经是另一个大项底下的子列表了）；Tab / ⇧Tab 挪到另一层、前面没有同组的项的，
  ///   从 1 起（成了新子列表的第一项）
  /// - 原来带前导零的（「01.」）换的时候按原来的位数补零
  /// - 前后看到的这几行里有代码块的围栏就不动（块里的「1.」是字）；改在代码块里的由调用方挡掉
  /// ponytail: 往前、往后各最多看 lookaround 行；一行只看开头 headLimit 个字（缩进超过五十几个的列表项认不出来）
  static func renumber(_ text: NSString, replacing range: NSRange, with string: String)
    -> [Replacement]
  {
    guard range.location >= 0, NSMaxRange(range) <= text.length else { return [] }
    let inserted = Array(string.utf16)
    let removedBreak = (range.location..<NSMaxRange(range)).contains {
      isBreak(text.character(at: $0))
    }
    // 只改了一行、挪了缩进（Tab / ⇧Tab）的那一项到了哪一层：前面没有同组的项时从 1 起
    var moved: Int?
    if !removedBreak, !inserted.contains(where: isBreak) {
      // 只改了一行：序号没变就不算。改的地方离行首比 headLimit 还远，序号一定没变
      guard let start = lineStart(text, before: range.location, within: headLimit) else {
        return []
      }
      let old = listItem(head(text, from: start).units)
      var new =
        (start..<range.location).map { text.character(at: $0) } + inserted
        + head(text, from: NSMaxRange(range)).units
      if new.count > headLimit { new.removeLast(new.count - headLimit) }
      let now = listItem(new)
      guard old != now else { return [] }
      if let old, let now, old.indent != now.indent { moved = now.indent }
    }
    let touched = text.lineRange(for: range)
    // 往前、往后看到整个断开的那一行（空行、不缩进的别的行）为止
    var windowStart = touched.location
    var looked = 0
    while windowStart > 0, looked < lookaround {
      let previous = text.lineRange(for: NSRange(location: windowStart - 1, length: 0))
      let line = head(text, from: previous.location)
      if isFence(line.units) { return [] }
      if breaksAll(line) { break }
      windowStart = previous.location
      looked += 1
    }
    var windowEnd = NSMaxRange(touched)
    looked = 0
    while windowEnd < text.length, looked < lookaround {
      let next = text.lineRange(for: NSRange(location: windowEnd, length: 0))
      let line = head(text, from: next.location)
      if isFence(line.units) { return [] }
      if breaksAll(line) { break }
      windowEnd = NSMaxRange(next)
      looked += 1
    }
    // 改之前碰到的行里、序号被删掉 / 改掉的（序号不在改动前面）那些项，每个缩进的第一项是几：删掉开头那项时下面的接着它。
    // 序号在改动前面的项还在，不算（在它后面插一个空行，下面那项不该变成 1）
    // 同时记下改之前碰到的行里有序项的缩进：这几层要重编
    var hint: [Int: Int] = [:]
    var touchedIndents = Set<Int>()
    // 改之前碰到的行里最浅的缩进（空行不算）：只删了几整行时，删的那一处后面那一行比它深的话是没碰过的子列表
    var shallowest = Int.max
    var position = touched.location
    while position < NSMaxRange(touched) {
      let line = text.lineRange(for: NSRange(location: position, length: 0))
      let lineHead = head(text, from: line.location)
      let units = lineHead.units
      if isFence(units) { return [] }
      if !isBlank(lineHead) {
        shallowest = min(shallowest, units.prefix { $0 == space || $0 == tab }.count)
      }
      if let item = listItem(units) {
        touchedIndents.insert(item.indent)
        if line.location + item.indent >= range.location, hint[item.indent] == nil {
          hint[item.indent] = item.number
        }
      }
      guard line.length > 0 else { break }
      position = NSMaxRange(line)
    }
    // 改之后的这几行
    let window = NSMutableString(
      string: text.substring(
        with: NSRange(location: windowStart, length: range.location - windowStart)))
    window.append(string)
    window.append(
      text.substring(
        with: NSRange(location: NSMaxRange(range), length: windowEnd - NSMaxRange(range))))
    let edit = NSRange(location: range.location - windowStart, length: inserted.count)
    // 改之后碰到的行（光是删掉的话是删的那一处所在的行）；改之前碰到的那几行在改之后到哪为止（这之后的行都是原样留下的）
    let edited = window.lineRange(for: edit)
    let untouched = NSMaxRange(touched) - NSMaxRange(range) + NSMaxRange(edit)
    var last: [Int: Int] = [:]
    var result: [Replacement] = []
    position = 0
    while position < window.length {
      let lineRange = window.lineRange(for: NSRange(location: position, length: 0))
      guard lineRange.length > 0 else { break }
      position = NSMaxRange(lineRange)
      let line = head(window, from: lineRange.location)
      if isFence(line.units) { return [] }
      if isBlank(line) {
        last.removeAll()
        continue
      }
      guard let item = listItem(line.units) else {
        let indent = line.units.prefix { $0 == space || $0 == tab }.count
        last = last.filter { $0.key < indent }
        // 改动后面原样留下的、不比它深的别的行：那几层的组断了，删掉的那项的编号不再往后带
        if lineRange.location >= untouched { hint = hint.filter { $0.key < indent } }
        continue
      }
      last = last.filter { $0.key <= item.indent }
      let markerStart = lineRange.location + item.indent
      let markerEnd = lineRange.location + item.contentStart
      // 改动后面原样留下的更浅的有序项：更深那几层删掉的项的编号作废（后面的子列表本来就在这一项底下，是另一组）。
      // 这次挪了缩进的那一项不算（⇧Tab 退出来的那项底下，原来的兄弟接着从 1 起）
      if lineRange.location >= untouched { hint = hint.filter { $0.key <= item.indent } }
      // 改之后碰到的行也算这一层被碰过；只删了东西时删的那一处所在的行，比删掉的那几行还深的不算（删掉「2. b」，原来在它
      // 底下、现在接到「1. a」底下的子列表没被碰过）
      if NSIntersectionRange(lineRange, edited).length > 0
        || NSLocationInRange(edit.location, lineRange),
        edit.length > 0 || item.indent <= shallowest
      {
        touchedIndents.insert(item.indent)
      }
      // 改动碰到了「数字. 」那一段：这次打的序号，照用
      let typed =
        edit.length > 0
        ? edit.location < markerEnd && NSMaxRange(edit) > markerStart
        : edit.location > markerStart && edit.location <= markerEnd
      // 序号在改动开头前面的（改在这一行的内容里）不动：换的位数一变，前面的光标就错位了；这次没碰到的缩进层不动
      let follows = markerStart >= edit.location && !typed && touchedIndents.contains(item.indent)
      guard follows else {
        last[item.indent] = item.number
        continue
      }
      var expected = last[item.indent].map { $0 + 1 }
      if expected == nil, let first = hint.removeValue(forKey: item.indent) { expected = first }
      // Tab / ⇧Tab 挪到另一层、前面没有同组的项：新子列表的第一项从 1 起
      if expected == nil, item.indent == moved, NSLocationInRange(edit.location, lineRange) {
        expected = 1
      }
      guard let number = expected, number <= maxNumber else {
        last[item.indent] = item.number
        continue
      }
      last[item.indent] = number
      guard number != item.number else { continue }
      result.append(
        Replacement(
          range: NSRange(location: windowStart + markerStart, length: item.digits),
          text: padded(number, like: item)))
    }
    return result
  }

  /// 序号写出来：原来带前导零的（「01」「007」）按原来的位数补零，别的照写
  private static func padded(_ number: Int, like item: ListItem) -> String {
    let text = String(number)
    guard item.digits > String(item.number).count, item.digits > text.count else { return text }
    return String(repeating: "0", count: item.digits - text.count) + text
  }

  /// 往前、往后各最多看几行；一行只看开头几个字（缩进 + 序号都在里面）
  static let lookaround = 2000
  static let headLimit = 64
  /// 序号最多九位（同 prefix）
  private static let maxNumber = 999_999_999

  /// 一行开头的有序项：缩进多长、几、数字几位、内容从哪开始（都是相对行首的 UTF-16）
  private struct ListItem: Equatable {
    var indent: Int
    var number: Int
    var digits: Int
    var contentStart: Int
  }

  private static func listItem(_ units: [UInt16]) -> ListItem? {
    guard let prefix = prefix(of: units), case .ordered(let number, _) = prefix.lead else {
      return nil
    }
    return ListItem(
      indent: prefix.indent, number: number, digits: prefix.markerLength - 1,
      contentStart: prefix.contentStart)
  }

  private static func isBreak(_ unit: UInt16) -> Bool {
    unit == 0x0A || unit == 0x0D || unit == 0x2028 || unit == 0x2029 || unit == 0x85
  }

  /// 从 location 起到行尾的开头 headLimit 个字；complete：这一行在 headLimit 以内就完了
  private static func head(_ text: NSString, from location: Int) -> (
    units: [UInt16], complete: Bool
  ) {
    var units: [UInt16] = []
    var index = location
    while index < text.length, units.count < headLimit {
      let unit = text.character(at: index)
      if isBreak(unit) { return (units, true) }
      units.append(unit)
      index += 1
    }
    return (units, index >= text.length)
  }

  /// location 往前 limit 个字以内的行首；更远（或者就在开头）给 nil / 0
  private static func lineStart(_ text: NSString, before location: Int, within limit: Int) -> Int? {
    var index = location
    while index > 0 {
      if isBreak(text.character(at: index - 1)) { return index }
      if location - index >= limit { return nil }
      index -= 1
    }
    return 0
  }

  private static func isBlank(_ line: (units: [UInt16], complete: Bool)) -> Bool {
    line.complete && line.units.allSatisfy { $0 == space || $0 == tab }
  }

  /// 空行，或者不缩进的别的行（段落、无序项、任务）：哪一组都到这里断开
  private static func breaksAll(_ line: (units: [UInt16], complete: Bool)) -> Bool {
    isBlank(line)
      || (listItem(line.units) == nil && line.units.first != space && line.units.first != tab)
  }

  private static func isFence(_ units: [UInt16]) -> Bool {
    NoteMarkdown.fence(count: units.count, at: { units[$0] }) != nil
  }

  /// 方框的 UTF-8 后两个字节（第一个都是 E2）→ 状态：☐ 98 90、◧ 97 A7、▣ 96 A3、☑ 98 91、☒ 98 92
  private static func boxState(_ second: UInt8, _ third: UInt8) -> State? {
    switch (second, third) {
    case (0x98, 0x90): .todo
    case (0x97, 0xA7): .doing
    case (0x96, 0xA3): .urgent
    case (0x98, 0x91): .done
    case (0x98, 0x92): .cancelled
    default: nil
    }
  }
}

extension Note {
  /// 这条便签里的任务做完几条 / 共几条（没有任务是 nil）：列表行、悬停预览卡上显示
  var taskProgress: (done: Int, total: Int)? { NoteTasks.progress(in: body) }

  /// 进度写出来的样子：「2 / 5」；旁白读「任务完成 2 项，共 5 项」
  static func progressText(_ progress: (done: Int, total: Int)) -> String {
    "\(progress.done) / \(progress.total)"
  }

  static func progressSpoken(_ progress: (done: Int, total: Int)) -> String {
    String(localized: "任务完成 \(progress.done) 项，共 \(progress.total) 项")
  }
}
