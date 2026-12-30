// 截图文件叫什么（设置 › 截图 › 高级「文件名」，2026-12-30）：一句带花括号的规则，出文件的那一刻换成当时的日期、时间、
// 前台 App。留空 = 原来的「截图 2026-09-24 22.46.10」。管截图出的每一种文件（存储、另存为的建议名、拖出去、拷贝成文件、共享）；
// 录屏、录音不跟。中英两种写法都认：规则会跟着同步到界面语言不一样的另一台电脑上。

import AppKit

enum ShotFileName {
  nonisolated enum Token: CaseIterable {
    case date, time, app, year, month, day, hour, minute, second

    var title: LocalizedStringResource {
      switch self {
      case .date: .init("shot.token.date", defaultValue: "日期", comment: "截图文件名规则里花括号中的词")
      case .time: .init("shot.token.time", defaultValue: "时间", comment: "截图文件名规则里花括号中的词")
      case .app: .init("shot.token.app", defaultValue: "App", comment: "截图文件名规则里花括号中的词")
      case .year: .init("shot.token.year", defaultValue: "年", comment: "截图文件名规则里花括号中的词")
      case .month: .init("shot.token.month", defaultValue: "月", comment: "截图文件名规则里花括号中的词")
      case .day: .init("shot.token.day", defaultValue: "日", comment: "截图文件名规则里花括号中的词")
      case .hour: .init("shot.token.hour", defaultValue: "时", comment: "截图文件名规则里花括号中的词")
      case .minute: .init("shot.token.minute", defaultValue: "分", comment: "截图文件名规则里花括号中的词")
      case .second: .init("shot.token.second", defaultValue: "秒", comment: "截图文件名规则里花括号中的词")
      }
    }

    /// 填进规则里的样子（跟界面语言）
    var text: String { "{\(String(localized: title))}" }
  }

  nonisolated private static let names: [String: Token] = Dictionary(
    Token.allCases.flatMap { token in
      [token.title.chinese, token.title.english].map { ($0.lowercased(), token) }
    }, uniquingKeysWith: { first, _ in first })

  /// 默认的规则，写成规则的样子（输入框里灰着的那一句）
  nonisolated static var standard: String {
    "\(ScreenshotOutput.fileNoun) \(Token.date.text) \(Token.time.text)"
  }

  nonisolated static func rule(_ defaults: UserDefaults = .standard) -> String {
    defaults.string(forKey: Prefs.screenshotFileName) ?? ""
  }

  /// 这会儿在用的 App 的名字；是 Kitty 自己（历史窗口、标注窗口）时没有
  static var frontApp: String? {
    let app = NSWorkspace.shared.frontmostApplication
    return app?.processIdentifier == ProcessInfo.processInfo.processIdentifier
      ? nil : app?.localizedName
  }

  /// 规则 → 文件名（不带扩展名）。认不出的花括号原样留着；磁盘、Windows 和网盘不收的字符换成「-」，不以「.」开头（会变成
  /// 隐藏文件），最多 200 字节（系统上限 255，留给序号和扩展名）。什么都不剩就用默认的。纯函数，配单测
  /// ponytail: 「/」也换成「-」，不当成子文件夹；要按月分文件夹时再在快速保存那里建
  nonisolated static func name(rule: String, date: Date, app: String?) -> String {
    let stamp = date.formatted(ScreenshotOutput.stamp).split(separator: " ").map(String.init)
    let days = stamp[0].split(separator: "-").map(String.init)
    let clock = stamp[1].split(separator: ".").map(String.init)
    let filled = rule.prefix(300).replacing(/\{([^{}]+)\}/) { match in
      switch names[match.1.lowercased()] {
      case .date: stamp[0]
      case .time: stamp[1]
      case .app: app ?? ""
      case .year: days[0]
      case .month: days[1]
      case .day: days[2]
      case .hour: clock[0]
      case .minute: clock[1]
      case .second: clock[2]
      case nil: String(match.0)
      }
    }
    var name = String(
      String.UnicodeScalarView(
        filled.unicodeScalars.map {
          "/\\:|?*\"<>".unicodeScalars.contains($0) || $0.properties.generalCategory == .control
            ? "-" : $0
        })
    ).replacing(/[ ]{2,}/, with: " ")
    let edges = CharacterSet.whitespaces.union(CharacterSet(charactersIn: "."))
    name = name.trimmingCharacters(in: edges)
    while name.utf8.count > 200 { name.removeLast() }
    name = name.trimmingCharacters(in: edges)
    return name.isEmpty
      ? "\(ScreenshotOutput.fileNoun) \(date.formatted(ScreenshotOutput.stamp))" : name
  }
}
