// 外部推送上岛（issue #78）：kittytools://notify 的网址怎么拆（NotifyLink）、字怎么收拾、点了能打开什么、限频；
// 发来的是谁（PublicLinks.outermostApp / key）。不碰偏好、不起岛。

import Foundation
import Testing

@testable import KittyTools

struct NotifyLinkTests {
  private func link(_ text: String) -> NotifyLink? { URL(string: text).flatMap(NotifyLink.init) }

  /// issue 里写的那条（+ 当空格）原样能用；字段名照 issue
  @Test func issueExampleParses() throws {
    let notice = try #require(
      link(
        "kittytools://notify?title=%E6%9E%84%E5%BB%BA%E5%AE%8C%E6%88%90&body=frontend+%E7%BC%96%E8%AF%91%E8%80%97%E6%97%B6+12s"
          + "&level=info&duration=4&openUrl=https%3A%2F%2Fgithub.com%2Fa%3Fb%3D1&bundleId=com.example.app"
      ))
    #expect(notice.title == "构建完成")
    #expect(notice.body == "frontend 编译耗时 12s")
    #expect(notice.level == .info)
    #expect(notice.duration == 4)
    #expect(notice.openURL == URL(string: "https://github.com/a?b=1"))
    #expect(notice.bundleID == "com.example.app")
  }

  /// 主机名不是 notify、没标题、标题只有空白、整条太长的都不认；其余字段可以都没有
  @Test func rejectsWhatIsNotANotice() {
    #expect(link("kittytools://run/clipboard") == nil)
    #expect(link("kittytools://notify?body=x") == nil)
    #expect(link("kittytools://notify?title=%20%0A%E2%80%8B") == nil)
    #expect(
      link("kittytools://notify?title=" + String(repeating: "a", count: NotifyLink.maxLength))
        == nil)
    #expect(link("kittytools://NOTIFY?title=ok") == NotifyLink(title: "ok"))
    #expect(link("kittytools://notify/?title=ok&title=second") == NotifyLink(title: "ok"))
  }

  /// 语气不认识的当 info（大小写不论）；duration 夹进 2…30，不是数、不是有限数的当没写
  @Test func levelAndDurationAreClamped() throws {
    #expect(try #require(link("kittytools://notify?title=a&level=ERROR")).level == .error)
    #expect(try #require(link("kittytools://notify?title=a&level=critical")).level == .info)
    #expect(try #require(link("kittytools://notify?title=a&duration=0.5")).duration == 2)
    #expect(try #require(link("kittytools://notify?title=a&duration=3600")).duration == 30)
    #expect(try #require(link("kittytools://notify?title=a&duration=inf")).duration == nil)
    #expect(try #require(link("kittytools://notify?title=a&duration=nan")).duration == nil)
    #expect(try #require(link("kittytools://notify?title=a&duration=soon")).duration == nil)
    #expect(try #require(link("kittytools://notify?title=a&bundleId=a%20b")).bundleID == nil)
    #expect(try #require(link("kittytools://notify?title=a&body=%20")).body == nil)
  }

  /// 改文字方向的、零宽的、控制字符去掉；连 emoji 的 U+200D 留着；标题里的换行变空格，说明里留着；超长截断加「…」
  @Test func textIsCleaned() {
    #expect(
      NotifyLink.clean("moc.\u{202E}elppa\u{200B}\u{0007}", limit: 80, keepsLines: false)
        == "moc.elppa")
    #expect(
      NotifyLink.clean("👨\u{200D}👩\u{200D}👧", limit: 80, keepsLines: false) == "👨\u{200D}👩\u{200D}👧"
    )
    #expect(NotifyLink.clean("a\r\nb\tc\u{2028}d", limit: 80, keepsLines: false) == "a b c d")
    #expect(NotifyLink.clean(" a\r\nb\u{2029}c ", limit: 80, keepsLines: true) == "a\nb\nc")
    #expect(NotifyLink.clean("一二三四五六", limit: 4, keepsLines: false) == "一二三…")
    #expect(NotifyLink.clean("一二三四", limit: 4, keepsLines: false) == "一二三四")
    let body = String(repeating: "长", count: 1000)
    #expect(
      NotifyLink.clean(body, limit: NotifyLink.bodyLimit, keepsLines: true).count
        == NotifyLink.bodyLimit)
  }

  /// App 发来的提示，点了能打开什么：https / http 能；file、本 App 的网址不能；别的只在默认打开方式就是发提示的那个 App 时能
  @Test func onlySafeLinksOpen() throws {
    let own: Set = ["kittytools", "kittytools-dev", "com.yy.kitty-tools.native"]
    let kettu = URL(filePath: "/Applications/Kettu.app")
    let finder = URL(filePath: "/System/Library/CoreServices/Finder.app")
    func opens(_ text: String, handler: URL? = nil, sender: URL? = kettu) throws -> Bool {
      NotifyLink.opens(
        try #require(URL(string: text)), handler: handler, sender: sender, ownSchemes: own)
    }
    #expect(try opens("https://github.com/x"))
    #expect(try opens("HTTP://example.com"))
    #expect(try !opens("https:///nohost"))
    #expect(try !opens("file:///Users/me/x.command", handler: finder, sender: finder))
    #expect(try !opens("kittytools://notify?title=again", handler: kettu))
    #expect(try !opens("KittyTools-Dev://run/clipboard", handler: kettu))
    #expect(try opens("kettu://session/1", handler: URL(filePath: "/Applications/Kettu.app/")))
    #expect(try !opens("smb://server/share", handler: finder))
    #expect(try !opens("ssh://host", handler: nil))
    #expect(
      try !opens("kettu://session/1", handler: kettu, sender: URL(filePath: "/Applications/A.app")))
  }

  /// 命令行发来的（issue #113）：装在「应用程序」里的 App 自己的链接能开；没有 App 认领的、系统自带 App 也认领的（默认打开方式
  /// 换成了第三方也一样）、不在「应用程序」里的、file、本 App 的网址不能
  @Test func commandLineOpensInstalledAppsLinks() throws {
    let kettu = URL(filePath: "/Applications/Kettu.app")
    let system = URL(filePath: "/System/Applications/Utilities/Terminal.app")
    func opens(_ text: String, handler: URL?, claimants: [URL]? = nil) throws -> Bool {
      NotifyLink.opens(
        try #require(URL(string: text)), handler: handler,
        claimants: claimants ?? [handler].compactMap(\.self),
        sender: nil, ownSchemes: ["kittytools"], home: URL(filePath: "/Users/me"))
    }
    #expect(try opens("https://github.com/x", handler: nil))
    #expect(try opens("kettu://session/1", handler: kettu))
    #expect(
      try opens("KETTU://session/1", handler: URL(filePath: "/Users/me/Applications/Kettu.app")))
    #expect(try !opens("kettu://session/1", handler: nil))
    #expect(try !opens("kettu://x", handler: URL(filePath: "/Users/me/Downloads/Kettu.app")))
    #expect(try !opens("kettu://x", handler: URL(filePath: "/Volumes/Kettu/Kettu.app")))
    #expect(try !opens("kettu://x", handler: URL(filePath: "/Applications/../tmp/Kettu.app")))
    #expect(
      try !opens(
        "shortcuts://run-shortcut?name=x",
        handler: URL(filePath: "/System/Applications/Shortcuts.app")))
    #expect(try !opens("ssh://host", handler: kettu, claimants: [kettu, system]))
    #expect(try !opens("file:///Applications/Kettu.app", handler: kettu))
    #expect(try !opens("kittytools://notify?title=again", handler: kettu))
  }

  /// 照这台 Mac 真的登记问一遍（只读，不打开）：一打开就动手的系统协议，命令行发来的一律不给按钮
  @MainActor @Test func systemActionLinksNeverOpen() throws {
    let cli = PublicLinks.Sender(key: PublicLinks.cliKey, name: nil, app: nil, bundleID: nil)
    for text in [
      "shortcuts://run-shortcut?name=x", "shortcuts://x-callback-url/run-shortcut?name=x",
      "ssh://host", "telnet://host", "x-man-page://ls", "tel:10086", "facetime://x", "smb://host/s",
      "vnc://host", "mailto:a@example.com", "x-apple.systempreferences:com.apple.preference",
      "file:///System/Applications/Calculator.app", "\(PublicLinks.scheme)://notify?title=x",
      "kitty-no-such-scheme://x",
    ] {
      #expect(PublicLinks.opener(of: try #require(URL(string: text)), from: cli) == nil, "\(text)")
    }
  }

  /// 限频：10 秒内第 6 条起停 60 秒（那一下 .mute，之后 .drop）；同样的字 3 秒内只出一次；来源之间互不影响
  @Test func throttleLimitsBursts() {
    var throttle = NotifyLink.Throttle()
    let start = Date(timeIntervalSince1970: 1_000_000)
    for index in 0..<5 {
      #expect(
        throttle.admit("cli", text: "\(index)", at: start.addingTimeInterval(Double(index)))
          == .show)
    }
    #expect(throttle.admit("cli", text: "5", at: start.addingTimeInterval(5)) == .mute)
    #expect(throttle.admit("cli", text: "6", at: start.addingTimeInterval(30)) == .drop)
    #expect(throttle.admit("app", text: "6", at: start.addingTimeInterval(30)) == .show)
    #expect(throttle.admit("cli", text: "7", at: start.addingTimeInterval(66)) == .show)
    #expect(throttle.admit("cli", text: "7", at: start.addingTimeInterval(67)) == .drop)
    #expect(throttle.admit("cli", text: "7", at: start.addingTimeInterval(70)) == .show)
    // 慢慢发的不算刷屏
    var slow = NotifyLink.Throttle()
    for index in 0..<20 {
      #expect(
        slow.admit("cli", text: "\(index)", at: start.addingTimeInterval(Double(index) * 3))
          == .show)
    }
  }

  /// sound：1 / true / default 响设置里选的；名字响那一声；0 / none / 不写不响；路径、file: 不认
  @Test func soundField() throws {
    func sound(_ value: String) throws -> NotifyLink.Sound? {
      try #require(link("kittytools://notify?title=a&sound=" + value)).sound
    }
    #expect(try #require(link("kittytools://notify?title=a")).sound == nil)
    #expect(try sound("1") == .preferred)
    #expect(try sound("TRUE") == .preferred)
    #expect(try sound("default") == .preferred)
    #expect(try sound("0") == nil)
    #expect(try sound("none") == nil)
    #expect(try sound("Glass") == .named("Glass"))
    #expect(try sound("My+Bell") == .named("My Bell"))
    #expect(try sound("..%2Fx") == nil)
    #expect(try sound("a%2Fb") == nil)
    #expect(try sound("file:bell.mp3") == nil)
  }

  /// openUrl 里的「+」不当空格（别的字段当）
  @Test func plusStaysInOpenURL() throws {
    let notice = try #require(
      link("kittytools://notify?title=a+b&openUrl=https%3A%2F%2Fx.com%2F%3Fq%3Dc+d"))
    #expect(notice.title == "a b")
    #expect(notice.openURL == URL(string: "https://x.com/?q=c+d"))
  }

  /// 认来源的 key：认得出的团队按团队 + bundle id，别的按 bundle id + 位置；团队编号只认大写字母和数字（要拼进签名要求）
  @Test func sourceKeys() {
    #expect(
      PublicLinks.key(bundleID: "com.a", team: "ABCDE12345", path: "/A.app")
        == "team:ABCDE12345:com.a")
    #expect(PublicLinks.key(bundleID: "com.a", team: nil, path: "/A.app") == "app:com.a@/A.app")
    #expect(PublicLinks.key(bundleID: "com.a", team: "", path: "/A.app") == "app:com.a@/A.app")
    #expect(PublicLinks.isTeamID("HTX9F4KG39"))
    #expect(!PublicLinks.isTeamID("X\" OR 1"))
    #expect(!PublicLinks.isTeamID(""))
    #expect(!PublicLinks.isTeamID("abc"))
  }

  /// 审计令牌里取进程号（第 6 个字）；长度不对是 nil；自己这个进程没退出
  @Test func auditTokenPid() {
    var token = audit_token_t()
    token.val.5 = UInt32(getpid())
    let data = withUnsafeBytes(of: token) { Data($0) }
    #expect(PublicLinks.pid(auditToken: data) == getpid())
    #expect(!PublicLinks.hasExited(auditToken: data))
    #expect(PublicLinks.pid(auditToken: Data([1, 2, 3])) == nil)
  }

  /// 发完就退出的发送方（2026-12-09 真机：终端里连发时 /usr/bin/open 常是退出了、还没被收走的僵尸）：僵尸和收走了的都算退出，
  /// 还在跑的不算
  @Test func exitedSendersIncludeZombies() throws {
    func spawn(_ path: String, _ args: [String]) throws -> pid_t {
      var pid: pid_t = 0
      let argv = ([path] + args).map { strdup($0) } + [nil]
      defer { for pointer in argv { free(pointer) } }
      #expect(posix_spawn(&pid, path, nil, nil, argv, nil) == 0)
      return pid
    }
    func token(_ pid: pid_t) -> Data {
      var token = audit_token_t()
      token.val.5 = UInt32(bitPattern: pid)
      return withUnsafeBytes(of: token) { Data($0) }
    }
    let quick = try spawn("/usr/bin/true", [])
    // 它退出后、还没被收走（不 waitpid）就要认成退出了：最多等 2 秒
    var exited = false
    for _ in 0..<200 where !exited {
      exited = PublicLinks.hasExited(auditToken: token(quick))
      if !exited { usleep(10_000) }
    }
    #expect(exited)
    var status: Int32 = 0
    // 这时还没收走：上面认出来的正是僵尸
    #expect(waitpid(quick, &status, WNOHANG) == quick)
    #expect(PublicLinks.hasExited(auditToken: token(quick)))
    let slow = try spawn("/bin/sleep", ["5"])
    #expect(!PublicLinks.hasExited(auditToken: token(slow)))
    kill(slow, SIGKILL)
    waitpid(slow, &status, 0)
  }

  /// 认来源：路径里最外层的 .app；不在 .app 里的（/usr/bin/open、脚本）是命令行
  @Test func senderIsTheOutermostApp() {
    #expect(
      PublicLinks.outermostApp(
        "/Applications/Google Chrome.app/Contents/Frameworks/Google Chrome Framework.framework/Helpers/Google Chrome Helper.app"
      )
        == "/Applications/Google Chrome.app")
    #expect(PublicLinks.outermostApp("/Applications/Kettu.app") == "/Applications/Kettu.app")
    #expect(
      PublicLinks.outermostApp("/Applications/Kettu.APP/Contents/MacOS/Kettu")
        == "/Applications/Kettu.APP")
    #expect(PublicLinks.outermostApp("/usr/bin/open") == nil)
    #expect(PublicLinks.outermostApp("/Users/me/bin/apply.sh") == nil)
  }

  /// 设置页「更多例子」：每一段里的网址都拆得开（$m 换成 jq 编出来的样子），Claude Code 那段是能并进设置的 JSON
  @Test func settingsExamplesWork() throws {
    let examples = ExternalNoticesPage.examples(scheme: "kittytools")
    #expect(
      examples.map(\.id) == ["shell", "activity", "ask", "claude-ask", "claude", "codex", "url"])
    var count = 0
    for example in examples {
      let code = example.code.replacingOccurrences(of: "$m", with: "%E9%9C%80%20ok")
      var rest = code[...]
      while let start = rest.range(of: "kittytools://notify?") {
        let tail = rest[start.lowerBound...]
        let end = tail.firstIndex { "\"'\\ ".contains($0) } ?? tail.endIndex
        let notice = try #require(link(String(tail[..<end])), "\(example.id)")
        #expect(!notice.title.isEmpty)
        count += 1
        rest = tail[end...]
      }
    }
    #expect(count == 5)
    // 带进度的那段：把变量换成跑起来的样子，网址都拆得开、进度在 0–1 里
    let task = try #require(examples.first { $0.id == "activity" }).code
      .replacingOccurrences(of: "$id", with: "backup-1")
      .replacingOccurrences(of: "$((i * 2))", with: "4").replacingOccurrences(of: "$i", with: "2")
    let links = task.split(separator: "\"").filter { $0.hasPrefix("kittytools://activity?") }
      .map { URL(string: String($0)).flatMap(ActivityLink.init) }
    #expect(links.map { $0?.state } == [.running, .done])
    #expect(links.first??.progress == 0.4)
    #expect(links.first??.notice.body == "2 / 4")
    for id in ["claude", "claude-ask"] {
      let claude = try #require(examples.first { $0.id == id })
      let json = try #require(
        JSONSerialization.jsonObject(with: Data(claude.code.utf8)) as? [String: Any])
      #expect(json["hooks"] != nil)
    }
  }
}
