// 强调色的用法（Shell/Accent.swift 文件头，mac-whisker §3「颜色」）：扫 KittyTools/ 的源码（去掉 // 注释），锁住
// 2026-12-16 全局排查时查出来的几种写法——系统强调色（Color.accentColor、controlAccentColor、AccentColor 资源）、
// 写死的品牌粉、系统的开关 / 分段样式（macOS 26 起只认 tint，换了强调色还是粉的）、链接样式的按钮；
// 每个 sheet / popover 的内容挂 .appAccent()（它们不继承外面的 .accentColor，屏外实测 27.3）。
// 读的是仓库里的源文件（#filePath）。

import Foundation
import Testing

struct AccentUsageTests {
  private static let root = URL(fileURLWithPath: #filePath).deletingLastPathComponent()
    .deletingLastPathComponent().appending(path: "KittyTools")

  /// 不许出现的写法 → 允许的文件（相对 KittyTools/）和为什么
  private static let forbidden: [(pattern: String, allowed: [String], why: String)] = [
    (#"Color\.accentColor"#, ["Shell/Accent.swift"], "用 Style.brand；Accent 解析系统强调色时才读它"),
    (#"controlAccentColor"#, [], "用 Style.brand（FB13688723：读它会让「多色」下部分 AppKit 控件退回系统蓝）"),
    (#""AccentColor""#, [], "资源只给系统控件当默认色，界面用 Style.brand"),
    (#"(^|[\s)}])\.accentColor\("#, ["Shell/Accent.swift"], "根视图用 .appAccent()"),
    (
      #"\.toggleStyle\(\.switch\)"#, ["Shell/Accent.swift"],
      "用 .toggleStyle(.accentSwitch)：26 起系统开关只认 tint"
    ),
    (
      #"\.pickerStyle\(\.segmented\)"#, ["Shell/Accent.swift"], "用 .accentSegmented()：26 起分段只认 tint"
    ),
    (#"\.buttonStyle\(\.link\)"#, [], "系统链接蓝：文字按钮用 .plain + Style.brandInk + .pointerStyle(.link)"),
    (
      #"(?i)FF4D7E|D12A5F|FF8FAB|255, ?77, ?126"#,
      // 访达右键预览里「Kitty Tools ▸」的方块：照访达扩展抄的品牌标识（扩展读不到强调色，同 App 图标）
      ["Shell/Accent.swift", "Settings/FinderMenuPreview.swift"],
      "品牌粉只在 AccentPalette.brandPink；强调色用 Style.brand"
    ),
  ]

  @Test func noHardWiredAccent() throws {
    var problems: [String] = []
    for (file, lines) in try Self.sources() {
      for (pattern, allowed, why) in Self.forbidden where !allowed.contains(file) {
        // NSRegularExpression：Swift 的 Regex 扫完全部源码要二十几秒
        let regex = try NSRegularExpression(pattern: pattern)
        for (index, line) in lines.enumerated()
        where regex.firstMatch(in: line, range: NSRange(line.startIndex..., in: line)) != nil {
          problems.append("\(file):\(index + 1) \(why)")
        }
      }
    }
    #expect(problems.isEmpty, "\(problems.joined(separator: "\n"))")
  }

  @Test func sheetsAndPopoversCarryTheAccent() throws {
    var problems: [String] = []
    var seen = 0
    for (file, lines) in try Self.sources() {
      let text = Array(lines.joined(separator: "\n"))
      for start in Self.modifierCalls(in: text, names: ["sheet", "popover"]) {
        seen += 1
        guard let content = Self.content(after: start, in: text) else {
          problems.append("\(file):\(Self.line(of: start, in: text)) 认不出内容")
          continue
        }
        if !String(content).contains("appAccent()") {
          problems.append("\(file):\(Self.line(of: start, in: text)) 内容没挂 .appAccent()")
        }
      }
    }
    #expect(seen > 10)  // 扫得到（路径、写法变了时别空跑过去）
    #expect(problems.isEmpty, "\(problems.joined(separator: "\n"))")
  }

  // MARK: - 扫源码

  /// KittyTools/ 下每个 .swift（相对路径 → 去掉 // 注释的各行；「://」不算注释）
  private static func sources() throws -> [(String, [String])] {
    let files = try #require(
      FileManager.default.enumerator(at: root, includingPropertiesForKeys: nil))
    var result: [(String, [String])] = []
    for case let url as URL in files where url.pathExtension == "swift" {
      let relative = String(url.path.dropFirst(root.path.count + 1))
      let lines = try String(contentsOf: url, encoding: .utf8).components(separatedBy: "\n").map(
        uncommented)
      result.append((relative, lines))
    }
    #expect(result.count > 100)
    return result
  }

  /// 一行去掉 // 之后的（网址里的「://」不算）
  private static func uncommented(_ line: String) -> String {
    var rest = line[...]
    while let range = rest.range(of: "//") {
      if range.lowerBound > line.startIndex, line[line.index(before: range.lowerBound)] == ":" {
        rest = rest[range.upperBound...]
        continue
      }
      return String(line[..<range.lowerBound])
    }
    return line
  }

  /// 「.sheet(」「.popover(」作为修饰符出现的位置（前面是空白、「)」或「}」；ShortcutsButton.sheet( 这种函数不算）
  private static func modifierCalls(in text: [Character], names: [String]) -> [Int] {
    var result: [Int] = []
    for name in names {
      let needle = Array(".\(name)(")
      var index = 0
      while index + needle.count <= text.count {
        if text[index..<index + needle.count].elementsEqual(needle),
          index == 0 || text[index - 1].isWhitespace || text[index - 1] == ")"
            || text[index - 1] == "}"
        {
          result.append(index + needle.count - 1)  // 指着「(」
        }
        index += 1
      }
    }
    return result
  }

  /// 「(」开始的参数之后那个尾随闭包的内容；没有尾随闭包（内容写在参数里）时是参数本身
  private static func content(after paren: Int, in text: [Character]) -> ArraySlice<Character>? {
    guard let close = matching(from: paren, open: "(", close: ")", in: text) else { return nil }
    var next = close + 1
    while next < text.count, text[next].isWhitespace { next += 1 }
    guard next < text.count, text[next] == "{" else { return text[paren...close] }
    guard let end = matching(from: next, open: "{", close: "}", in: text) else { return nil }
    return text[next...end]
  }

  /// 和 start 处的括号配对的那个（跳过字符串字面量里的）
  private static func matching(
    from start: Int, open: Character, close: Character, in text: [Character]
  ) -> Int? {
    var depth = 0
    var inString = false
    var index = start
    while index < text.count {
      let character = text[index]
      if inString {
        if character == "\\" {
          index += 1
        } else if character == "\"" {
          inString = false
        }
      } else if character == "\"" {
        inString = true
      } else if character == open {
        depth += 1
      } else if character == close {
        depth -= 1
        if depth == 0 { return index }
      }
      index += 1
    }
    return nil
  }

  private static func line(of index: Int, in text: [Character]) -> Int {
    text[..<index].count { $0 == "\n" } + 1
  }
}
