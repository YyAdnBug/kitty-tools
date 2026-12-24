// 别的程序推上刘海岛的一条提示（issue #78，2026-12-09 拍板页 https://claude.ai/artifact/6cXH7wst7hDb1ysMeDJQo7「全部按推荐」，
// PLAN §10「外部推送」）：公开网址 kittytools://notify?title=…&body=…&level=…&duration=…&openUrl=…&bundleId=…&sound=…（Dev 版
// kittytools-dev://；字段名照 issue 写的，sound 是同日用户加的：响不响由发的那一方定，响哪一声在设置里选）。这里只放纯函数，配单测（NotifyLinkTests）：拆网址、收拾字、点了能打开什么、限频。
// 谁发来的、问不问、上不上岛在 PublicLinks.swift。网址和字段发布后只加不改（别人的脚本、AI 工具的钩子写死了它）。

import Foundation

nonisolated struct NotifyLink: Equatable, Sendable {
  /// 语气（level）：决定停多久、出错时抖一下、来源图标角上的小圆点。不认识的当 info
  enum Level: String, Sendable {
    case info, success, warning, error
  }

  /// 要不要响一声（sound）：1 / true / yes / default 响设置里选的那一声；写一个声音的名字（系统自带的、个人「声音」文件夹里的）
  /// 就响它（这台 Mac 上没有时响设置里那一声）。不写、0 / false / no / none 不响。名字只认一段字，不认文件路径
  enum Sound: Equatable, Sendable {
    case preferred
    case named(String)
  }

  var title: String
  var body: String?
  var level = Level.info
  /// 停多久（秒，已经夹进 durationRange）；nil = 按语气和「提示停多久」
  var duration: Double?
  /// 点岛时打开的网址（还没过 opens：要知道是谁发的才能判断）
  var openURL: URL?
  /// 点岛时切到前面的 App（只认长得像 bundle id 的；装没装在用的那一刻查）
  var bundleID: String?
  var sound: Sound?

  /// 整条网址最长多少字节（再长的不认）
  static let maxLength = 8192
  static let titleLimit = 80
  static let bodyLimit = 400
  static let durationRange = 2.0...30.0

  init(title: String, body: String? = nil, level: Level = .info) {
    self.title = title
    self.body = body
    self.level = level
  }

  /// 公开网址拆开的字段（notify、activity 共用）：主机名对得上、整条不超过 maxLength 才拆。同名的字段取第一个；
  /// 字里的「+」当空格（issue 的例子就是这么写的，网页表单的老规矩；要真的加号写 %2B），openUrl 里的不换（网址里的加号是加号）
  struct Fields {
    private let items: [URLQueryItem]

    init?(_ url: URL, host: String) {
      guard url.absoluteString.utf8.count <= NotifyLink.maxLength,
        url.host()?.lowercased() == host,
        let items = URLComponents(url: url, resolvingAgainstBaseURL: false)?
          .percentEncodedQueryItems
      else { return nil }
      self.items = items
    }

    func value(_ name: String, plusIsSpace: Bool = true) -> String? {
      let raw = items.first { $0.name == name }?.value
      return (plusIsSpace ? raw?.replacingOccurrences(of: "+", with: " ") : raw)?
        .removingPercentEncoding
    }
  }

  /// 拆网址：主机名是 notify、标题收拾完不空才算；认不出的字段不管
  init?(_ url: URL) {
    guard let fields = Fields(url, host: "notify") else { return nil }
    self.init(fields)
    if title.isEmpty { return nil }
  }

  /// 标题没写（收拾完是空的）时是空串：要不要由调用方定
  init(_ fields: Fields) {
    title = Self.clean(fields.value("title") ?? "", limit: Self.titleLimit, keepsLines: false)
    body = fields.value("body").map { Self.clean($0, limit: Self.bodyLimit, keepsLines: true) }
      .flatMap { $0.isEmpty ? nil : $0 }
    level = fields.value("level").flatMap { Level(rawValue: $0.lowercased()) } ?? .info
    duration = fields.value("duration").flatMap(Double.init).flatMap { seconds in
      seconds.isFinite
        ? min(max(seconds, Self.durationRange.lowerBound), Self.durationRange.upperBound) : nil
    }
    openURL = fields.value("openUrl", plusIsSpace: false).flatMap { URL(string: $0) }
    bundleID = fields.value("bundleId").flatMap { Self.isBundleID($0) ? $0 : nil }
    sound = fields.value("sound").flatMap(Self.sound)
  }

  /// sound 字段（纯函数）：见 Sound
  static func sound(_ text: String) -> Sound? {
    let word = text.trimmingCharacters(in: .whitespaces)
    switch word.lowercased() {
    case "1", "true", "yes", "default": return .preferred
    case "", "0", "false", "no", "none": return nil
    default:
      // 自己选的文件（file:…）是设置里的事，网址里不认
      guard !word.hasPrefix(ReminderSound.filePrefix), ReminderSound.isValid(word) else {
        return nil
      }
      return .named(word)
    }
  }

  /// 收拾要画到屏幕上、念给读屏的字：去掉控制字符和格式字符（改文字方向的、零宽的；留着连接 emoji 的 U+200D），
  /// tab 和（不留行时的）换行变空格，行分隔符当换行；首尾空白去掉；超过 limit 个字截断加「…」
  static func clean(_ text: String, limit: Int, keepsLines: Bool) -> String {
    var scalars = String.UnicodeScalarView()
    for scalar in text.unicodeScalars {
      switch scalar.properties.generalCategory {
      case .control:
        if scalar == "\n" {
          scalars.append(keepsLines ? "\n" : " ")
        } else if scalar == "\t" {
          scalars.append(" ")
        }
      // \r 和别的控制字符都丢（\r\n 只留 \n）
      case .format:
        if scalar == "\u{200D}" { scalars.append(scalar) }
      case .lineSeparator, .paragraphSeparator:
        scalars.append(keepsLines ? "\n" : " ")
      default:
        scalars.append(scalar)
      }
    }
    let trimmed = String(scalars).trimmingCharacters(in: .whitespacesAndNewlines)
    guard trimmed.count > limit else { return trimmed }
    return trimmed.prefix(limit - 1).trimmingCharacters(in: .whitespacesAndNewlines) + "…"
  }

  /// 长得像 bundle id：字母、数字、点、连字符，1–255 个
  static func isBundleID(_ text: String) -> Bool {
    (1...255).contains(text.utf8.count)
      && text.unicodeScalars.allSatisfy {
        ("a"..."z").contains($0) || ("A"..."Z").contains($0) || ("0"..."9").contains($0)
          || $0 == "." || $0 == "-"
      }
  }

  /// openUrl 能不能打开（纯函数）：https / http（有主机）能；file://（指到 .command、.app 会直接运行）、本 App 自己的网址
  /// （ownSchemes：绕一圈）、没有 App 认领的（handler 是 nil）一律不行。别的协议看是谁发的：
  /// - 某个 App 发的（sender）：默认打开方式（handler）就是它自己时能——那是它自己的链接。
  /// - 命令行发的（sender 是 nil；issue #113）：handler 装在「应用程序」里，而且没有系统自带的 App 也认领（claimants）这个协议。
  /// 「一打开就动手」的链接分两种：系统自带 App 认领的（shortcuts:// 直接跑快捷指令，ssh:// telnet:// 开终端，tel: 拨号，smb://
  /// 连服务器……）不给——按「有没有系统 App 认领」挡，不列名单：ssh 的默认打开方式常被换成别的终端，只看 handler 挡不住。
  /// 第三方 App 自己的链接给：认不出哪条会动手（kettu:// 也可能），名单也列不全；命令行程序本来就能自己 open 它们，这里反倒多一步
  /// 你点一下，按钮上写着交给谁，同浏览器问「要打开“X”吗」。只认「应用程序」里的：下载文件夹、磁盘映像里的 App 系统也会登记，
  /// 点一下别变成第一次运行它。比位置前先解开替身（/Applications/Safari.app 就是一个）
  static func opens(
    _ url: URL, handler: URL?, claimants: [URL] = [], sender: URL?, ownSchemes: Set<String>,
    home: URL = .homeDirectory
  ) -> Bool {
    guard let scheme = url.scheme?.lowercased(), !ownSchemes.contains(scheme), scheme != "file"
    else { return false }
    if scheme == "https" || scheme == "http" { return url.host()?.isEmpty == false }
    guard let handler else { return false }
    let path = realPath(handler)
    if let sender { return path == realPath(sender) }
    let folders = ["/Applications/", home.path + "/Applications/"]
    return folders.contains { path.hasPrefix($0) }
      && !claimants.contains { realPath($0).hasPrefix("/System/") }
  }

  /// 解开替身以后的位置（比两个 App 是不是同一个）
  static func realPath(_ app: URL) -> String {
    app.resolvingSymlinksInPath().standardizedFileURL.path
  }

  /// 限频（拍板第 9 项）：每个来源 window 秒内最多 burst 条，超了停 pause 秒（这一下回 .mute，岛上说一次）；
  /// 同一个来源同样的字 echo 秒内只出一次
  struct Throttle {
    enum Verdict: Equatable { case show, drop, mute }

    static let burst = 5
    static let window: TimeInterval = 10
    static let pause: TimeInterval = 60
    static let echo: TimeInterval = 3

    private var recent: [String: [Date]] = [:]
    private var mutedUntil: [String: Date] = [:]
    private var last: [String: (text: String, at: Date)] = [:]

    mutating func admit(_ source: String, text: String, at now: Date) -> Verdict {
      if let until = mutedUntil[source], now < until { return .drop }
      if let previous = last[source], previous.text == text,
        now.timeIntervalSince(previous.at) < Self.echo
      {
        return .drop
      }
      var stamps = (recent[source] ?? []).filter { now.timeIntervalSince($0) < Self.window }
      guard stamps.count < Self.burst else {
        mutedUntil[source] = now.addingTimeInterval(Self.pause)
        recent[source] = nil
        return .mute
      }
      stamps.append(now)
      recent[source] = stamps
      last[source] = (text, now)
      return .show
    }
  }
}
