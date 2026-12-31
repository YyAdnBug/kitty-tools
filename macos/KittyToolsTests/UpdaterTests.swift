// 应用内更新：GitHub release 列表的 JSON 解析（混着 Windows 版）、版本比较（纯逻辑）；整条安装链路按需启用——拿 build-dmg.sh 打出来的
// 真 zip 走「下载（file://）→ 解包 → 校验 → 替换」，替换的是临时目录里的假 App，不碰「应用程序」：
//   TEST_RUNNER_KITTY_UPDATE_ZIP="$PWD/macos/build/Kitty Tools_0.1.0_arm64.zip" xcodebuild -project \
//     macos/KittyTools.xcodeproj -scheme KittyTools test -only-testing:KittyToolsTests/UpdaterTests
import Foundation
import Testing
import os

@testable import KittyTools

struct UpdaterTests {
  nonisolated private static let zipPath =
    ProcessInfo.processInfo.environment["KITTY_UPDATE_ZIP"]

  /// 一个 release 的 JSON（GitHub release 列表里的一项）
  private static func entry(
    tag: String, assets: [(String, String)], draft: Bool = false, prerelease: Bool = false
  ) -> String {
    let list = assets.map { #"{"name":"\#($0.0)","browser_download_url":"\#($0.1)"}"# }
    return
      #"{"tag_name":"\#(tag)","html_url":"https://github.com/YyAdnBug/kitty-tools/releases/tag/\#(tag)","draft":\#(draft),"prerelease":\#(prerelease),"assets":[\#(list.joined(separator: ","))]}"#
  }

  /// 只有这一个 release 的列表
  private static func payload(tag: String, assets: [(String, String)]) -> Data {
    Data("[\(entry(tag: tag, assets: assets))]".utf8)
  }

  @Test func parsesLatestRelease() throws {
    let data = Self.payload(
      tag: "macos-v0.2.0",
      assets: [
        ("Kitty.Tools_0.2.0_arm64.dmg", "https://github.com/x/y/releases/download/a/b.dmg"),
        ("Kitty.Tools_0.2.0_arm64.zip", "https://github.com/x/y/releases/download/a/b.zip"),
      ])
    let release = try #require(try Updater.release(from: data))
    #expect(release.version == "0.2.0")
    #expect(release.archive.absoluteString.hasSuffix("b.zip"))
    #expect(release.page.absoluteString.hasSuffix("macos-v0.2.0"))
  }

  @Test func ignoresOtherTagsMissingZipAndPlainHTTP() throws {
    let zip = [("K_0.2.0_arm64.zip", "https://github.com/x/y/b.zip")]
    #expect(try Updater.release(from: Self.payload(tag: "v0.2.0", assets: zip)) == nil)
    #expect(
      try Updater.release(
        from: Self.payload(tag: "macos-v0.2.0", assets: [("K.dmg", "https://github.com/x/y/b.dmg")])
      )
        == nil)
    #expect(
      try Updater.release(
        from: Self.payload(
          tag: "macos-v0.2.0", assets: [("K_arm64.zip", "http://example.com/b.zip")]))
        == nil)
  }

  /// 读的是 release 列表（E13）：Windows 版和 mac 版发在同一个仓库，windows-v* 排在最前（GitHub 的 latest 也是它）时
  /// 照样挑出版本号最大的 macos-v*；草稿、预发布、没有 zip 的跳过；列表里没有 mac 版是 nil
  @Test func picksNewestMacReleaseFromMixedList() throws {
    let zip = { (version: String) in
      [
        (
          "Kitty.Tools_\(version)_arm64.zip",
          "https://github.com/x/y/releases/download/\(version)/b.zip"
        )
      ]
    }
    let windows = [("Kitty.Tools_0.1.1_x64-setup.exe", "https://github.com/x/y/w.exe")]
    let list = [
      Self.entry(tag: "windows-v0.1.1", assets: windows),
      Self.entry(tag: "macos-v0.8.0", assets: zip("0.8.0"), draft: true),
      Self.entry(tag: "macos-v0.7.2", assets: zip("0.7.2"), prerelease: true),
      Self.entry(tag: "macos-v0.7.0", assets: zip("0.7.0")),
      Self.entry(tag: "windows-v0.1.0", assets: windows),
      Self.entry(tag: "macos-v0.7.10", assets: [("K.dmg", "https://github.com/x/y/b.dmg")]),
      Self.entry(tag: "macos-v0.7.1", assets: zip("0.7.1")),
      Self.entry(tag: "macos-v0.6.0", assets: zip("0.6.0")),
    ]
    let release = try #require(
      try Updater.release(from: Data("[\(list.joined(separator: ","))]".utf8)))
    #expect(release.version == "0.7.1")
    #expect(release.archive.absoluteString.contains("/0.7.1/"))
    #expect(release.page.absoluteString.hasSuffix("macos-v0.7.1"))
    // 只有 Windows 版、空列表：没有
    #expect(try Updater.release(from: Data("[\(list[0]),\(list[4])]".utf8)) == nil)
    #expect(try Updater.release(from: Data("[]".utf8)) == nil)
    // 不是列表（读到的还是单个 release 的格式）：解析失败，当成没查成
    #expect(throws: (any Error).self) {
      try Updater.release(from: Data(list[3].utf8))
    }
  }

  /// 更新清单（#12，build-dmg.sh 写的那个形状）：认得出就是那一版、校验值收成小写；网址不是 https、校验值不是 64 位
  /// 十六进制、版本号带别的字、缺键、不是 JSON 都是 nil（退回 API），多出来的键不管
  @Test func parsesManifest() throws {
    func manifest(
      version: String = "0.8.1",
      url: String =
        "https://github.com/YyAdnBug/kitty-tools/releases/download/macos-v0.8.1/Kitty.Tools_0.8.1_arm64.zip",
      sha256: String = String(repeating: "AB", count: 32), extra: String = #","size":123"#
    ) -> Data {
      Data(
        #"{"version":"\#(version)","url":"\#(url)","sha256":"\#(sha256)","page":"https://github.com/YyAdnBug/kitty-tools/releases/tag/macos-v\#(version)"\#(extra)}"#
          .utf8)
    }
    let release = try #require(Updater.release(fromManifest: manifest()))
    #expect(release.version == "0.8.1")
    #expect(release.archive.absoluteString.hasSuffix("/macos-v0.8.1/Kitty.Tools_0.8.1_arm64.zip"))
    #expect(release.page.absoluteString.hasSuffix("/tag/macos-v0.8.1"))
    #expect(release.sha256 == String(repeating: "ab", count: 32))
    #expect(Updater.release(fromManifest: manifest(extra: #","notes":"新的键","size":1"#)) != nil)
    #expect(Updater.release(fromManifest: manifest(url: "http://example.com/K_arm64.zip")) == nil)
    #expect(Updater.release(fromManifest: manifest(sha256: "abc")) == nil)
    #expect(
      Updater.release(fromManifest: manifest(sha256: String(repeating: "g", count: 64))) == nil)
    #expect(Updater.release(fromManifest: manifest(version: "0.8.1-beta")) == nil)
    // 构建号（2026-12-17）：可选，一到三段数字的字符串才认、不对就当没有（这一版照样认）；测试版的清单必须有，读出来是测试版
    #expect(release.build == nil && !release.prerelease)
    let built = manifest(extra: #","build":"20261217.0630""#)
    #expect(Updater.release(fromManifest: built)?.build == "20261217.0630")
    #expect(Updater.release(fromManifest: built)?.name == "0.8.1", "正式版只写版本号")
    for bad in [#""1.2.3.4""#, #""abc""#, #""""#, "20261217"] {
      let release = Updater.release(fromManifest: manifest(extra: #","build":\#(bad)"#))
      #expect(release != nil && release?.build == nil, "\(bad)")
    }
    let beta = try #require(Updater.release(fromManifest: built, beta: true))
    #expect(beta.prerelease && beta.name == "0.8.1 (20261217.0630)")
    #expect(Updater.release(fromManifest: manifest(), beta: true) == nil, "测试版没有构建号不认")
    #expect(Updater.release(fromManifest: manifest(version: "")) == nil)
    #expect(Updater.release(fromManifest: Data(#"{"version":"0.8.1"}"#.utf8)) == nil)
    #expect(Updater.release(fromManifest: Data("<html>404</html>".utf8)) == nil)
    // Intel 上自己编的（PR #21）：清单里只有 arm64 的包，不认（退回 API）
    #expect(Updater.release(fromManifest: manifest(), suffix: "_x86_64.zip") == nil)
    // 地址只认这个站上本仓库的 release（GitCode 国内分发）：别的仓库、别的主机、另一个站上的都不认
    #expect(
      Updater.release(
        fromManifest: manifest(url: "https://github.com/x/y/releases/download/a/K_arm64.zip"))
        == nil)
    #expect(Updater.release(fromManifest: manifest(), site: .gitcode) == nil)
    let gitcode = Data(
      #"{"version":"0.8.1","url":"https://gitcode.com/yyandbug/kitty-tools/releases/download/macos-v0.8.1/Kitty.Tools_0.8.1_arm64.zip","sha256":"\#(String(repeating: "ab", count: 32))","page":"https://gitcode.com/yyandbug/kitty-tools/releases/macos-v0.8.1"}"#
        .utf8)
    #expect(Updater.release(fromManifest: gitcode, site: .gitcode)?.site == .gitcode)
    #expect(Updater.release(fromManifest: gitcode) == nil)
    let phishing = String(decoding: gitcode, as: UTF8.self).replacingOccurrences(
      of: "https://gitcode.com/yyandbug/kitty-tools/releases/macos-v0.8.1",
      with: "https://gitcode.com.example.com/yyandbug/kitty-tools/releases/x")
    #expect(Updater.release(fromManifest: Data(phishing.utf8), site: .gitcode) == nil)
  }

  /// 清单里这一版的摘要（第七轮体检 N4）：中文界面读 summary、英文读 summaryEn（没有就不显示，不退回中文），只要第一句；
  /// 老清单没有、类型不对、空的都只是没有 notes，那一版照样认
  @Test func manifestCarriesSummary() throws {
    func manifest(_ extra: String) -> Data {
      Data(
        #"{"version":"0.11.0","url":"https://github.com/YyAdnBug/kitty-tools/releases/download/macos-v0.11.0/Kitty.Tools_0.11.0_arm64.zip","sha256":"\#(String(repeating: "ab", count: 32))","size":1,"page":"https://github.com/YyAdnBug/kitty-tools/releases/tag/macos-v0.11.0"\#(extra)}"#
          .utf8)
    }
    let both = manifest(
      #","summary":"截图历史能搜图里的字。还有别的。","summaryEn":"Screenshot History can search text in images. And more.""#
    )
    #expect(Updater.release(fromManifest: both, isEnglish: false)?.notes == "截图历史能搜图里的字。")
    #expect(
      Updater.release(fromManifest: both, isEnglish: true)?.notes
        == "Screenshot History can search text in images.")
    let chineseOnly = manifest(#","summary":"截图历史能搜图里的字。""#)
    #expect(Updater.release(fromManifest: chineseOnly, isEnglish: false)?.notes != nil)
    #expect(Updater.release(fromManifest: chineseOnly, isEnglish: true)?.notes == nil)
    #expect(Updater.release(fromManifest: chineseOnly, isEnglish: true)?.version == "0.11.0")
    // 老清单、类型不对、空的
    for extra in [
      "", #","summary":42"#, #","summary":["x"]"#, #","summary":"   ""#, #","summary":null"#,
    ] {
      let release = try #require(Updater.release(fromManifest: manifest(extra), isEnglish: false))
      #expect(release.notes == nil)
    }
  }

  /// 摘要按不可信输入收拾（N4）：控制字符、换行变空格，方向覆盖这类看不见的字去掉，空白并成一个，一个字后面最多 3 个组合附加符号；
  /// 只要第一句（「15.0」不算句末）；太长截到 maxNotes、补「…」；空的是 nil
  @Test func notesAreSanitized() throws {
    #expect(Updater.notes(nil) == nil)
    #expect(Updater.notes(" \n\t ") == nil)
    #expect(Updater.notes("片段成了\n单独的\u{0007}功能。新插件") == "片段成了 单独的 功能。")
    #expect(Updater.notes("Kitty \u{202E}evil\u{200B} text") == "Kitty evil text")
    #expect(Updater.notes("Needs macOS 15.0 or later. Then more.") == "Needs macOS 15.0 or later.")
    #expect(Updater.notes("No full stop at all") == "No full stop at all")
    #expect(Updater.notes("Wow! More") == "Wow!")
    #expect(Updater.notes("👨‍👩‍👧 family") == "👨‍👩‍👧 family")  // 零宽连接符留着
    // 上千个组合附加符号叠在一个字上（只算 1 个字，截不掉）：留 3 个
    let stacked = try #require(
      Updater.notes("a" + String(repeating: "\u{0301}", count: 1000) + "b"))
    #expect(stacked.unicodeScalars.count == 5)
    #expect(stacked == "a\u{0301}\u{0301}\u{0301}b")
    #expect(Updater.notes("e\u{0301}te\u{0301}") == "e\u{0301}te\u{0301}")  // 正常的照旧
    let long = Updater.notes(String(repeating: "长", count: 500))
    #expect(long?.count == Updater.maxNotes)
    #expect(long?.hasSuffix("…") == true)
    // 菜单那一行：约 40 个半角字宽，中文算两个
    #expect(Updater.brief("短的", columns: Updater.menuColumns) == "短的")
    #expect(
      Updater.brief(String(repeating: "字", count: 30), columns: 40)
        == String(repeating: "字", count: 20) + "…")
    #expect(
      Updater.brief(String(repeating: "a", count: 50), columns: 40)
        == String(repeating: "a", count: 40) + "…")
  }

  /// 岛上「有新版本 x」的详情（N4）：有摘要时先说改了什么、再接着说怎么更新（有句号接成两句，截短了的用分号）；跳过了的、
  /// 换不了的照旧只说那一句
  @Test func availableDetailLeadsWithNotes() {
    let release = Updater.Release(
      version: "0.11.0", archive: URL(string: "https://example.com/K_arm64.zip")!,
      page: Updater.releasesPage, notes: "截图历史能搜图里的字。")
    func text(_ resource: LocalizedStringResource) -> String { String(localized: resource) }
    let detail = text(
      Updater.availableDetail(release, skipping: false, obstacle: nil, statusItem: true))
    #expect(detail == "截图历史能搜图里的字。" + text("点菜单栏图标，选「更新到 \(release.version)」"))
    var english = release
    english.notes = "Screenshot History can search text in images."
    #expect(
      text(Updater.availableDetail(english, skipping: false, obstacle: nil, statusItem: false))
        == "Screenshot History can search text in images. " + text("到 设置 › 关于 里点「更新并重新打开」"))
    var clipped = release
    clipped.notes = "截图历史能搜图里的…"
    #expect(
      text(Updater.availableDetail(clipped, skipping: false, obstacle: nil, statusItem: false))
        == ["截图历史能搜图里的…", text("到 设置 › 关于 里点「更新并重新打开」")].joinedAsClauses())
    let skipped = text(
      Updater.availableDetail(release, skipping: true, obstacle: nil, statusItem: true))
    #expect(!skipped.contains("截图历史"))
    let blocked = text(
      Updater.availableDetail(release, skipping: false, obstacle: .notInstalled, statusItem: true))
    #expect(blocked == Updater.Obstacle.notInstalled.reason)
    var bare = release
    bare.notes = nil
    #expect(
      text(Updater.availableDetail(bare, skipping: false, obstacle: nil, statusItem: false))
        == text("到 设置 › 关于 里点「更新并重新打开」"))
    // 长摘要（评审：0.8.0–0.9.0 的第一句都到 160 字）：岛上只放约两行，「怎么更新」那句整句在
    let changelog = AboutTab.releases.filter { ["0.8.0", "0.8.1", "0.9.0"].contains($0.version) }
    #expect(changelog.count == 3)
    let hint = text("点菜单栏图标，选「更新到 \(release.version)」")
    for entry in changelog {
      for summary in [entry.summary, entry.summaryEn ?? ""] {
        var long = release
        long.notes = Updater.notes(summary)
        let detail = text(
          Updater.availableDetail(long, skipping: false, obstacle: nil, statusItem: true))
        #expect(detail.hasSuffix(hint))
        let head = detail.dropLast(hint.count)
        #expect(head.reduce(0) { $0 + ($1.isASCII ? 1 : 2) } <= Updater.islandColumns + 4)
      }
    }
  }

  /// 两个站上同一个文件的地址只差 base：更新包先从清单先回来的那个站下、另一个站在后；取消过一次就反过来
  @Test func mirrorsBetweenSites() throws {
    let github = try #require(
      URL(
        string:
          "https://github.com/YyAdnBug/kitty-tools/releases/download/macos-v0.11.0/Kitty.Tools_0.11.0_arm64.zip"
      ))
    let gitcode = try #require(
      URL(
        string:
          "https://gitcode.com/yyandbug/kitty-tools/releases/download/macos-v0.11.0/Kitty.Tools_0.11.0_arm64.zip"
      ))
    #expect(Updater.Site.mirror(of: github) == gitcode)
    #expect(Updater.Site.mirror(of: gitcode) == github)
    #expect(
      Updater.Site.mirror(of: try #require(URL(string: "https://example.com/a_arm64.zip"))) == nil)
    let release = Updater.Release(
      version: "0.11.0", archive: github, page: Updater.Site.github.releasesPage)
    #expect(Updater.sources(of: release, flipped: false) == [github, gitcode])
    #expect(Updater.sources(of: release, flipped: true) == [gitcode, github])
    #expect(
      Updater.Site.gitcode.manifest.absoluteString.hasSuffix(
        "/releases/download/macos-update/macos-update.json"))
    #expect(
      Updater.Site.github.manifest.absoluteString.hasSuffix(
        "/releases/latest/download/macos-update.json"))
  }

  /// 下载：前一个地址没下成就换下一个（这里用 file://：不存在的文件出错，换到存在的那个）
  @Test func downloadFallsBackToNextSite() async throws {
    let work = FileManager.default.temporaryDirectory.appending(path: "UpdaterTests-\(UUID())")
    defer { try? FileManager.default.removeItem(at: work) }
    try FileManager.default.createDirectory(at: work, withIntermediateDirectories: true)
    let present = work.appending(path: "present.zip")
    try Data("zip".utf8).write(to: present)
    let (file, _) = try await Updater.download(
      [work.appending(path: "missing.zip"), present], progress: { _ in })
    defer { try? FileManager.default.removeItem(at: file) }
    #expect(try Data(contentsOf: file) == Data("zip".utf8))
  }

  /// 更新包按这份 App 的架构挑（PR #21）：Intel 上只认 _x86_64.zip，release 里只有 _arm64.zip 时没有更新（换上去打不开）
  @Test func picksArchiveForThisArchitecture() throws {
    #expect(Updater.archiveSuffix == "_arm64.zip")
    let both = Self.payload(
      tag: "macos-v0.2.0",
      assets: [
        ("Kitty.Tools_0.2.0_arm64.zip", "https://github.com/x/y/a.zip"),
        ("Kitty.Tools_0.2.0_x86_64.zip", "https://github.com/x/y/x.zip"),
      ])
    #expect(try Updater.release(from: both)?.archive.lastPathComponent == "a.zip")
    #expect(
      try Updater.release(from: both, suffix: "_x86_64.zip")?.archive.lastPathComponent == "x.zip")
    let armOnly = Self.payload(
      tag: "macos-v0.2.0", assets: [("Kitty.Tools_0.2.0_arm64.zip", "https://github.com/x/y/a.zip")]
    )
    #expect(try Updater.release(from: armOnly, suffix: "_x86_64.zip") == nil)
  }

  /// 先读清单、读到就不碰 API；清单 404（老 release 没有它）、连不上、解不出来时读 API 的列表；API 限流（403 / 429）时
  /// 报的是「限流了」、指到发布页，不是笼统的「返回 403」（#12）。全是假的网络，不联网
  @MainActor @Test func latestReadsManifestThenFallsBackToAPI() async throws {
    let sha = String(repeating: "0", count: 64)
    let manifest = Data(
      #"{"version":"0.9.0","url":"https://github.com/YyAdnBug/kitty-tools/releases/download/macos-v0.9.0/K_0.9.0_arm64.zip","sha256":"\#(sha)","page":"https://github.com/YyAdnBug/kitty-tools/releases/tag/macos-v0.9.0"}"#
        .utf8)
    let list = Data(
      "[\(Self.entry(tag: "macos-v0.8.5", assets: [("K_0.8.5_arm64.zip", "https://github.com/x/y/b.zip")]))]"
        .utf8)
    struct Offline: Error {}
    /// 清单那一头怎么答（nil = 连不上），API 那一头怎么答；记下问了哪几个
    /// GitCode 的清单这里一律连不上（两个站一起问的那一段在下一个测试）
    func latest(manifest: (Data, Int)?, api: (Data, Int)) async throws -> (
      Updater.Release?, Set<String>
    ) {
      var asked: Set<String> = []
      let release = try await Updater.latest { url in
        asked.insert(url.host() ?? "")
        if url.host() == "api.github.com" { return api }
        guard let manifest, url.host() == "github.com" else { throw Offline() }
        return manifest
      }
      return (release, asked)
    }
    let (fromManifest, asked) = try await latest(manifest: (manifest, 200), api: (list, 200))
    #expect(fromManifest?.version == "0.9.0" && fromManifest?.sha256 == sha)
    #expect(fromManifest?.site == .github)
    #expect(!asked.contains("api.github.com"), "读到清单就不再问 API")
    for reply in [(Data("Not Found".utf8), 404), (Data("{}".utf8), 200), nil] as [(Data, Int)?] {
      let (fromAPI, asked) = try await latest(manifest: reply, api: (list, 200))
      #expect(fromAPI?.version == "0.8.5" && fromAPI?.sha256 == nil && fromAPI?.site == .github)
      #expect(asked == ["github.com", "gitcode.com", "api.github.com"])
    }
    #expect(try await latest(manifest: nil, api: (Data(), 404)).0 == nil, "还没有 release")
    for status in [403, 429] {
      await #expect(throws: UpdateError.self) {
        try await latest(manifest: nil, api: (Data(), status))
      }
      let words = Updater.apiFailure(status)
      #expect(words.contains("限流") && words.contains("发布页"), "\(words)")
    }
    #expect(Updater.apiFailure(500) == "GitHub 返回 500")
  }

  /// 两个站的清单一起问（GitCode 国内分发）：头一份认得出的到了再等另一个站一小会（grace），两份都到取版本号大的、一样新用
  /// 先到的；另一个站卡着（睡一小时，真等了就撞上时限）就在 grace 之后用头一份、卡着的那个被取消；先回来的认不出（GitHub 回
  /// 404 网页）就等另一个。不按秒数判断：全量并跑时主线程会被别的测试占着，所以「稍后才到」的那份只晚 50 毫秒、grace 给足。
  /// 时限 30 分钟：机器很忙时 5 分钟不够，一撞上测试进程就重启、后面的用例都不跑（2026-12-24）
  @MainActor @Test(.timeLimit(.minutes(30))) func newestManifestAcrossSites() async throws {
    let sha = String(repeating: "0", count: 64)
    func manifest(_ site: Updater.Site, _ version: String) -> Data {
      Data(
        #"{"version":"\#(version)","url":"\#(site.base)releases/download/macos-v\#(version)/K_\#(version)_arm64.zip","sha256":"\#(sha)","page":"\#(site.base)releases/macos-v\#(version)"}"#
          .utf8)
    }
    /// GitCode 马上回，GitHub 晚 50 毫秒回；github 是 nil = GitHub 卡着
    func newest(
      gitcode: String, github: String?, grace: Duration = .seconds(60)
    ) async -> Updater.Release? {
      await Updater.firstManifest(grace: grace) { url in
        guard url.host() == "github.com" else { return (manifest(.gitcode, gitcode), 200) }
        guard let github else {
          try await Task.sleep(for: .seconds(3600))
          return (Data(), 200)
        }
        try await Task.sleep(for: .milliseconds(50))
        return (manifest(.github, github), 200)
      }
    }
    // 发版后 GitCode 还是上一版、先回，GitHub 的新版稍后到：用新的（2026-12-14 发 0.11.0 时的那一阵）
    let newer = await newest(gitcode: "0.10.6", github: "0.11.0")
    #expect(newer?.version == "0.11.0" && newer?.site == .github)
    // 先到的那份更新：不被后到的旧版换掉
    #expect(await newest(gitcode: "0.11.0", github: "0.10.6")?.site == .gitcode)
    // 一样新：用先到的（记下的站照旧是先回的，国内记着 GitCode）
    let same = await newest(gitcode: "0.11.0", github: "0.11.0")
    #expect(same?.version == "0.11.0" && same?.site == .gitcode)
    // GitHub 卡着：等过 grace 用 GitCode 那份
    let hanging = await newest(gitcode: "0.9.0", github: nil, grace: .milliseconds(100))
    #expect(hanging?.version == "0.9.0" && hanging?.site == .gitcode)
    let notFound = await Updater.firstManifest { url in
      if url.host() == "github.com" { return (Data("<html>".utf8), 404) }
      try await Task.sleep(for: .milliseconds(50))
      return (manifest(.gitcode, "0.9.0"), 200)
    }
    #expect(notFound?.site == .gitcode)
    #expect(await Updater.firstManifest { _ in (Data("<html>".utf8), 200) } == nil)
  }

  /// 清单给了校验值：下好的包对不上就在解包之前拒绝（包随后删掉）；对得上才往下走（这里是个假包，走到 ditto 解不开）
  @Test func checksArchiveDigestBeforeUnpacking() async throws {
    let work = FileManager.default.temporaryDirectory.appending(path: "UpdaterTests-\(UUID())")
    defer { try? FileManager.default.removeItem(at: work) }
    let target = work.appending(path: "Apps/Kitty Tools.app")
    try FileManager.default.createDirectory(at: target, withIntermediateDirectories: true)
    let archive = try #require(URL(string: "https://github.com/x/y/K_arm64.zip"))
    let ok = try #require(
      HTTPURLResponse(url: archive, statusCode: 200, httpVersion: nil, headerFields: nil))
    func attempt(sha256: String, response: URLResponse? = nil) async throws -> UpdateError? {
      let zip = work.appending(path: "\(UUID()).zip")
      try Data("not a zip".utf8).write(to: zip)
      do {
        try await Updater.replace(
          target,
          with: .init(
            version: "0.9.0", archive: archive, page: Updater.releasesPage, sha256: sha256),
          zip: zip, response: response ?? ok)
      } catch let error as UpdateError {
        #expect(!FileManager.default.fileExists(atPath: zip.path), "下好的包用完就删")
        return error
      }
      return nil
    }
    // 校验值对不上：算网络问题（给「重试」，第五轮体检 E10）
    let mismatch = try await attempt(sha256: String(repeating: "0", count: 64))
    #expect(mismatch?.errorDescription?.contains("校验值") == true)
    #expect(mismatch.map { Updater.failureKind($0, lowOnSpace: true) } == .network)
    // printf 'not a zip' | shasum -a 256
    let real = "a3989126344744ef800dbc88bf7e744853f3f2eac75c9ab3301f4e845ef22078"
    let unpack = try await attempt(sha256: real)
    #expect(unpack?.errorDescription == "更新包解不开")
    // 解不开：空间够算别的（给发布页），磁盘快满了算磁盘满
    #expect(unpack.map { Updater.failureKind($0, lowOnSpace: false) } == .other)
    #expect(unpack.map { Updater.failureKind($0, lowOnSpace: true) } == .diskFull)
    // 服务器不是 200：网络问题
    let failed = try #require(
      HTTPURLResponse(url: archive, statusCode: 503, httpVersion: nil, headerFields: nil))
    let status = try await attempt(sha256: real, response: failed)
    #expect(status.map { Updater.failureKind($0, lowOnSpace: false) } == .network)
  }

  /// build-dmg.sh 写的清单和 App 读的是同一个文件名、同几个键（发版后才会发现对不上，单测先比对）
  @Test func buildScriptWritesTheManifestTheAppReads() throws {
    let script = try String(
      contentsOf: URL(fileURLWithPath: #filePath).deletingLastPathComponent()
        .deletingLastPathComponent().appending(path: "build-dmg.sh"),
      encoding: .utf8)
    #expect(script.contains("/\(Updater.manifestName)\""))
    #expect(
      script.contains("{version: $version, url: $url, sha256: $sha256, size: $size, page: $page}"))
    // 第七轮体检 N4：这一版的摘要两个键，名字和 release(fromManifest:) 读的一样
    #expect(script.contains("{summary: $entry.summary, summaryEn: $entry.summaryEn}"))
    // 更新包的名字跟着架构走，和 Updater.archiveSuffix 的两种对得上（PR #21）
    #expect(script.contains("ARCH=\"${ARCH:-arm64}\""))
    #expect(script.contains("ZIP=\"$OUT/${STEM}_${ARCH}.zip\""))
    // 测试版频道（2026-12-17）：构建号写进包和清单，测试版清单的名字、标签和 Updater 的一样
    #expect(script.contains("CURRENT_PROJECT_VERSION=\"$BUILD\""))
    #expect(script.contains("+ {build: $build}"))
    #expect(
      script.contains(
        "TAG=\"\(Updater.betaTag)\" && MANIFEST=\"$OUT/\(Updater.betaManifestName)\""))
    let beta = try String(
      contentsOf: URL(fileURLWithPath: #filePath).deletingLastPathComponent()
        .deletingLastPathComponent().appending(path: "build-beta.sh"),
      encoding: .utf8)
    #expect(beta.contains("TAG=\(Updater.betaTag);"))
    #expect(beta.contains("/\(Updater.betaManifestName)\""))
    #expect(
      Updater.betaManifest.absoluteString.hasSuffix(
        "/releases/download/macos-beta/macos-beta.json"))
  }

  @Test func comparesVersionsNumerically() {
    #expect(Updater.isNewer("0.1.10", than: "0.1.9"))
    #expect(Updater.isNewer("0.2.0", than: "0.1.0"))
    #expect(Updater.isNewer("1.0.0", than: "0.9.9"))
    #expect(!Updater.isNewer("0.1.0", than: "0.1.0"))
    #expect(!Updater.isNewer("0.1.0", than: "0.2.0"))
    // 构建号（测试版频道）：先比版本号，一样才比它；哪边没有就当一样（老清单、API 那条路）
    #expect(
      Updater.isNewer(
        "0.12.0", build: "20261217.0930", than: "0.12.0", currentBuild: "20261217.0630"))
    #expect(
      !Updater.isNewer(
        "0.12.0", build: "20261217.0630", than: "0.12.0", currentBuild: "20261217.0630"))
    #expect(
      Updater.isNewer(
        "0.12.0", build: "20261218.0005", than: "0.12.0", currentBuild: "20261217.2355"))
    #expect(Updater.isNewer("0.12.0", build: "20261217.0630", than: "0.12.0", currentBuild: "1"))
    #expect(!Updater.isNewer("0.11.1", build: "20261220.0000", than: "0.12.0", currentBuild: "1"))
    #expect(Updater.isNewer("0.12.1", build: "1", than: "0.12.0", currentBuild: "20261220.0000"))
    #expect(!Updater.isNewer("0.12.0", build: "20261217.0630", than: "0.12.0"))
    #expect(!Updater.isNewer("0.12.0", than: "0.12.0", currentBuild: "20261217.0630"))
  }

  /// 抢先体验 = 测试版频道（2026-12-17）：开着时同时问测试版的清单（固定标签 macos-beta），和正式版那份取新的（一样新取正式版：
  /// 同号的正式版构建号更大，测试版用户自动回到正式版）；测试版清单没问到、认不出用正式版；正式版那头一个都没问到时有测试版就
  /// 不报错。关着时一个字不变：不问测试版的清单
  @MainActor @Test func earlyAccessAlsoReadsBetaManifest() async throws {
    let sha = String(repeating: "0", count: 64)
    let base = "https://github.com/YyAdnBug/kitty-tools/releases/"
    func manifest(_ version: String, build: String?, tag: String) -> Data {
      let extra = build.map { #","build":"\#($0)""# } ?? ""
      return Data(
        #"{"version":"\#(version)","url":"\#(base)download/\#(tag)/K_arm64.zip","sha256":"\#(sha)","page":"\#(base)tag/\#(tag)"\#(extra)}"#
          .utf8)
    }
    let stable = manifest("0.12.0", build: "20261220.0100", tag: "macos-v0.12.0")
    struct Offline: Error {}
    /// stable / beta：两份清单怎么答（nil = 连不上）；GitCode 连不上、API 一律限流。记下问没问测试版的清单
    func latest(early: Bool, stable: Data?, beta: Data?) async throws -> (Updater.Release?, Bool) {
      var askedBeta = false
      let release = try await Updater.latest(earlyAccess: early) { url in
        if url == Updater.betaManifest {
          askedBeta = true
          guard let beta else { throw Offline() }
          return (beta, 200)
        }
        if url.host() == "api.github.com" { return (Data(), 403) }
        guard let stable, url.host() == "github.com" else { throw Offline() }
        return (stable, 200)
      }
      return (release, askedBeta)
    }
    // 开着：测试版比正式版新（版本号大、或同号构建号大）就用测试版
    let newer = manifest("0.12.1", build: "20261221.0300", tag: "macos-beta")
    let (beta, asked) = try await latest(early: true, stable: stable, beta: newer)
    #expect(asked && beta?.prerelease == true && beta?.name == "0.12.1 (20261221.0300)")
    #expect(beta?.sha256 == sha)
    let sameVersion = manifest("0.12.0", build: "20261221.0300", tag: "macos-beta")
    #expect(try await latest(early: true, stable: stable, beta: sameVersion).0?.prerelease == true)
    // 同号的正式版后打包（构建号大）：用正式版
    let older = manifest("0.12.0", build: "20261219.2300", tag: "macos-beta")
    let (back, _) = try await latest(early: true, stable: stable, beta: older)
    #expect(back?.prerelease == false && back?.name == "0.12.0")
    // 测试版清单没问到 / 认不出（没有构建号）：用正式版
    #expect(try await latest(early: true, stable: stable, beta: nil).0?.prerelease == false)
    let noBuild = manifest("0.13.0", build: nil, tag: "macos-beta")
    #expect(try await latest(early: true, stable: stable, beta: noBuild).0?.version == "0.12.0")
    // 正式版那头一个都没问到（API 限流）：有测试版就用它，没有照旧报错
    #expect(try await latest(early: true, stable: nil, beta: newer).0?.prerelease == true)
    await #expect(throws: UpdateError.self) {
      try await latest(early: true, stable: nil, beta: nil)
    }
    // 关着：不问测试版的清单
    let (plain, askedOff) = try await latest(early: false, stable: stable, beta: newer)
    #expect(!askedOff && plain?.version == "0.12.0" && plain?.prerelease == false)
    // API 列表里的预发布（测试版那个 release 也是）一律跳过
    let list = Data(
      "[\(Self.entry(tag: "macos-v0.13.0", assets: [("K_arm64.zip", "https://github.com/x/y/b.zip")], prerelease: true))]"
        .utf8)
    #expect(try Updater.release(from: list) == nil)

    // 查的这一阵开关拨了（P1 评审）：这次的结果不算，按新口径再查。开着查到一半关掉 → 正式版，测试版清单只问了第一轮那一次
    var early = true
    var betaCalls = 0
    let settled = try await Updater.settledLatest(earlyAccess: { early }) { url in
      if url == Updater.betaManifest {
        betaCalls += 1
        early = false
        return (newer, 200)
      }
      guard url.host() == "github.com" else { throw Offline() }
      return (stable, 200)
    }
    #expect(settled?.prerelease == false && betaCalls == 1)
  }

  /// 定时检查的间隔：正式版一天一次，开着抢先体验 4 小时一次
  @Test func checksMoreOftenWithEarlyAccess() {
    #expect(Updater.interval(earlyAccess: false) == .seconds(86_400))
    #expect(Updater.interval(earlyAccess: true) == .seconds(14_400))
  }

  /// 抢先体验关着时预发布当没有（P1 评审）：角标 / 底栏（nudge）不提、退出时不装后台下好的预发布包；关掉那一下
  /// （dropPrereleases）发现的和下好的预发布都扔掉，正式版留着
  @Test func prereleasesDontCountWhenEarlyAccessIsOff() {
    let zip = URL(
      string: "https://github.com/YyAdnBug/kitty-tools/releases/download/macos-v0.11.0/K.zip")!
    let beta = Updater.Release(
      version: "0.11.0", archive: zip, page: Updater.releasesPage, prerelease: true)
    let stable = Updater.Release(version: "0.10.5", archive: zip, page: Updater.releasesPage)
    #expect(Updater.counts(beta, earlyAccess: false) == nil)
    #expect(Updater.counts(beta, earlyAccess: true) == beta)
    #expect(Updater.counts(stable, earlyAccess: false) == stable)
    // 退出时装不装：预发布要抢先体验还开着；正式版照旧
    func installs(
      _ ready: Updater.Release, early: Bool, onQuit: Bool = true, skipped: String? = nil
    )
      -> Bool
    {
      Updater.installsPrepared(
        ready, available: ready, skipped: skipped, installOnQuit: onQuit, earlyAccess: early)
    }
    #expect(!installs(beta, early: false))
    #expect(installs(beta, early: true))
    #expect(installs(stable, early: false))
    #expect(!installs(stable, early: false, onQuit: false))
    #expect(!installs(stable, early: false, skipped: "0.10.5"))
    #expect(
      !Updater.installsPrepared(
        beta, available: stable, skipped: nil, installOnQuit: true, earlyAccess: true))
    // 测试版按带构建号的名字认：同号的两版不是同一个包，跳过一版不连累下一版
    let first = Updater.Release(
      version: "0.12.0", archive: zip, page: Updater.releasesPage, prerelease: true,
      build: "20261217.0630")
    let second = Updater.Release(
      version: "0.12.0", archive: zip, page: Updater.releasesPage, prerelease: true,
      build: "20261217.0930")
    #expect(!Updater.same(first, second) && Updater.same(first, first))
    #expect(Updater.nudge(second, skipped: first.name) == second)
    #expect(Updater.nudge(first, skipped: first.name) == nil)
    #expect(!installs(first, early: true, skipped: "0.12.0 (20261217.0630)"))
    #expect(installs(second, early: true, skipped: "0.12.0 (20261217.0630)"))
    // 关掉那一下：发现的、下好的预发布都不要了，关于页回到「检查更新」
    let updater = Updater(state: .available(beta), skipped: nil, ready: beta)
    updater.dropPrereleases()
    #expect(updater.available == nil && updater.ready == nil && updater.nudge == nil)
    #expect(updater.state == .idle)
    // 正式版不动
    let kept = Updater(state: .available(stable), skipped: nil, ready: stable)
    kept.dropPrereleases()
    #expect(kept.available == stable && kept.ready == stable)
  }

  /// 已经发现的新版本在复查期间、没查成时留着（菜单栏角标、面板底栏的「更新到 x」不跟着闪），
  /// 查到更新的换成新的，查到已是最新、开始安装才清
  @Test func installingWordsFollowProgress() {
    // 岛上的后半句和关于页那句话：不知道下了多少 → 下载中的百分比 → 下完了在装
    #expect(Updater.installingDetail(nil) == "装好会自动重新打开")
    #expect(Updater.installingDetail(0) == "已下载 0%")
    #expect(Updater.installingDetail(0.42) == "已下载 42%")
    #expect(Updater.installingDetail(1) == "正在安装，装好会自动重新打开")
    #expect(Updater.installingLine("0.5.0", progress: nil) == "正在更新到 0.5.0…")
    #expect(Updater.installingLine("0.5.0", progress: 0.42) == "正在下载 0.5.0 · 42%")
    #expect(Updater.installingLine("0.5.0", progress: 1) == "正在安装 0.5.0…")
  }

  @Test func downloadReportsProgress() async throws {
    // 系统的 async download 不回调写了多少（2026-10-13 实测），进度是从任务的字节数上读的：下一个本地文件，
    // 报出来的都在 0…1、最后到 1，文件完整
    let source = FileManager.default.temporaryDirectory.appending(
      path: "kitty-update-\(UUID().uuidString).bin")
    defer { try? FileManager.default.removeItem(at: source) }
    try Data((0..<3_000_000).map { UInt8(truncatingIfNeeded: $0) }).write(to: source)
    let reported = OSAllocatedUnfairLock(initialState: [Double]())
    let (file, _) = try await Updater.download(source) { fraction in
      reported.withLock { $0.append(fraction) }
    }
    defer { try? FileManager.default.removeItem(at: file) }
    #expect(try Data(contentsOf: file).count == 3_000_000)
    let fractions = reported.withLock { $0 }
    #expect(fractions.last == 1)
    #expect(fractions.allSatisfy { (0...1).contains($0) })
  }

  @Test func knownUpdateSurvivesRecheck() throws {
    let archive = try #require(URL(string: "https://example.com/Kitty.zip"))
    let release = Updater.Release(version: "0.9.0", archive: archive, page: Updater.releasesPage)
    let newer = Updater.Release(version: "0.9.1", archive: archive, page: Updater.releasesPage)
    #expect(Updater(state: .available(release)).available == release)
    #expect(Updater().available == nil)
    for state in [Updater.State.checking, .idle, .failed("检查更新失败")] {
      #expect(Updater.available(release, after: state) == release)
      #expect(Updater.available(nil, after: state) == nil)
    }
    #expect(Updater.available(release, after: .available(newer)) == newer)
    #expect(Updater.available(release, after: .upToDate) == nil)
    #expect(Updater.available(release, after: .installing(release)) == nil)
    #expect(Updater.available(release, after: .installed(release)) == nil)
  }

  /// 新版本换上了、退出却被取消（B5）：不再显示「正在安装」，进度清掉、没有「更新到 x」；之后再查更新不去 GitHub、
  /// 状态不变（测试宿主是开发版，真去查的话会变成「开发版不自动更新」）
  @MainActor @Test func cancelledQuitAfterInstallSaysInstalled() async throws {
    let archive = try #require(URL(string: "https://example.com/Kitty.zip"))
    let release = Updater.Release(version: "0.9.0", archive: archive, page: Updater.releasesPage)
    let updater = Updater(state: .installing(release), progress: 1)
    updater.quitCancelled(release, trigger: .page)
    #expect(updater.state == .installed(release))
    #expect(updater.progress == nil && updater.available == nil)
    #expect(await updater.check(.page))
    #expect(updater.state == .installed(release))
    await updater.install(.page)
    #expect(updater.state == .installed(release), "没有可装的了：不会再装一遍")
  }

  /// 重开的脚本（2026-12-31，真的 sh、假的 open）：等旧进程没了才打开；没成接着试，成了就停；一直不成有上限；
  /// 记录写不进去也照样打开；新开的 App 删掉的记录不再写回来
  @MainActor @Test func relaunchRetriesUntilOpened() async throws {
    let work = FileManager.default.temporaryDirectory.appending(path: "UpdaterTests-\(UUID())")
    defer { try? FileManager.default.removeItem(at: work) }
    try FileManager.default.createDirectory(at: work, withIntermediateDirectories: true)

    /// 前 failing 次报 -609 的 open；返回它被叫了几次、记录
    func run(failing: Int, record keeps: Bool = true) async throws -> (calls: Int, record: String?)
    {
      let id = UUID().uuidString
      let calls = work.appending(path: "calls-\(id)")
      let open = work.appending(path: "open-\(id)")
      let record = work.appending(path: "record-\(id)")
      let old = Process()
      old.executableURL = URL(filePath: "/bin/sleep")
      old.arguments = ["0.3"]
      try old.run()
      try """
      #!/bin/sh
      /bin/kill -0 \(old.processIdentifier) 2>/dev/null && echo early >>"\(calls.path)"
      echo "$1" >>"\(calls.path)"
      [ $(/usr/bin/grep -c . "\(calls.path)") -gt \(failing) ] && exit 0
      echo "_LSOpenURLsWithCompletionHandler() failed with error -609." >&2
      exit 1
      """.write(to: open, atomically: true, encoding: .utf8)
      try FileManager.default.setAttributes([.posixPermissions: 0o755], ofItemAtPath: open.path)
      if keeps { try Data("start\n".utf8).write(to: record) }
      let status = try await Subprocess.run(
        "/bin/sh",
        [
          "-c", Updater.relaunchScript(open: "'\(open.path)'", pause: 0.01), "/A b/Kitty.app",
          "\(old.processIdentifier)", record.path,
        ], timeout: .seconds(60)
      ).status
      #expect(status == 0 || failing >= Updater.relaunchTries)
      let said = try String(contentsOf: calls, encoding: .utf8).split(separator: "\n")
      #expect(said.allSatisfy { $0 == "/A b/Kitty.app" }, "旧进程还在就打开了，或者路径不对")
      return (said.count, try? String(contentsOf: record, encoding: .utf8))
    }

    async let first = run(failing: 0)
    async let third = run(failing: 2)
    async let never = run(failing: 1000)
    async let unrecorded = run(failing: 1, record: false)
    let results = try await (first, third, never, unrecorded)
    #expect(results.0.calls == 1)
    #expect(results.1.calls == 3)
    #expect(results.2.calls == Updater.relaunchTries)
    #expect(results.3.calls == 2 && results.3.record == nil)

    // 从记录里那一刻算起，不拿现在的时间比：全量并行时这条可能被晾上几分钟
    func read(_ record: String?, after seconds: Double = 2) throws -> Updater.Relaunch {
      let record = try #require(record)
      let gone = try #require(record.firstMatch(of: /gone (\d+)/).flatMap { Double($0.1) })
      return Updater.Relaunch(record: record, now: Date(timeIntervalSince1970: gone + seconds))
    }
    #expect(try read(results.0.record).result == .reopened)
    let retried = try read(results.1.record)
    #expect(retried.result == .reopened && retried.failures == 2 && retried.codes == ["-609"])
    #expect(try read(results.2.record).result == .openFailed)
    #expect(try read(results.0.record, after: 300).result == .neverStarted)
  }

  /// 记录 → 日志：各种断在半路的
  @MainActor @Test func relaunchRecordTellsWhatHappened() {
    let now = Date(timeIntervalSince1970: 1000)
    func result(_ record: String) -> Updater.Relaunch.Result {
      Updater.Relaunch(record: record, now: now).result
    }
    #expect(result("start\n") == .neverExited)
    #expect(result("") == .neverExited)
    // 开起来的那一刻，那一次 open 多半还没回话
    #expect(result("start\ngone 998\n") == .reopened)
    #expect(result("start\ngone 700\n") == .interrupted)
    #expect(result("start\ngone 700\nexit 1 error -600.\n") == .interrupted)
    let relaunch = Updater.Relaunch(
      record:
        "start\ngone 997\nexit 1 The application /Users/me/Kitty.app cannot be opened, error=Error Domain=NSOSStatusErrorDomain Code=-609 \"x\"\n",
      now: now)
    #expect(relaunch.logLabel == "reopened · after 3 s · open failed 1 -609", "路径不进日志")
  }

  /// 整条链路：好包能换上；版本号对不上、包被改过（签名失效）都拒绝、原 App 不动；
  /// 签名有效但文件所有人可写的包装上后权限收紧（权限不在签名里）
  @Test(.enabled(if: zipPath != nil)) func installsSignedArchiveAndRejectsTampered() async throws {
    let zip = URL(filePath: try #require(Self.zipPath))
    let work = FileManager.default.temporaryDirectory.appending(path: "UpdaterTests-\(UUID())")
    defer { try? FileManager.default.removeItem(at: work) }
    let target = work.appending(path: "Apps/Kitty Tools.app")
    func makeOldApp() throws {
      try? FileManager.default.removeItem(at: target)
      try FileManager.default.createDirectory(
        at: target.appending(path: "Contents"), withIntermediateDirectories: true)
      try Data("old".utf8).write(to: target.appending(path: "Contents/marker"))
    }
    // 包里 App 的版本号
    let peek = work.appending(path: "peek")
    try await Self.shell("/usr/bin/ditto", ["-x", "-k", zip.path, peek.path])
    let info = try #require(
      NSDictionary(contentsOf: peek.appending(path: "Kitty Tools.app/Contents/Info.plist")))
    let version = try #require(info["CFBundleShortVersionString"] as? String)
    let build = try #require(info["CFBundleVersion"] as? String)

    // 版本号对不上：拒绝，原 App 还在
    try makeOldApp()
    await #expect(throws: UpdateError.self) {
      try await Updater.replace(
        target,
        with: .init(version: version + ".1", archive: zip, page: Updater.releasesPage))
    }
    #expect(FileManager.default.fileExists(atPath: target.appending(path: "Contents/marker").path))
    // 清单写的构建号和包里的对不上（测试版频道）：同样拒绝
    await #expect(throws: UpdateError.self) {
      try await Updater.replace(
        target,
        with: .init(
          version: version, archive: zip, page: Updater.releasesPage, build: build + "1"))
    }
    #expect(FileManager.default.fileExists(atPath: target.appending(path: "Contents/marker").path))

    // 包被改过（签名失效）：拒绝
    let tamperedApp = peek.appending(path: "Kitty Tools.app")
    try Data("x".utf8).write(to: tamperedApp.appending(path: "Contents/Resources/changelog.json"))
    let tampered = work.appending(path: "tampered.zip")
    try await Self.shell(
      "/usr/bin/ditto", ["-c", "-k", "--keepParent", tamperedApp.path, tampered.path])
    await #expect(throws: UpdateError.self) {
      try await Updater.replace(
        target, with: .init(version: version, archive: tampered, page: Updater.releasesPage))
    }
    #expect(FileManager.default.fileExists(atPath: target.appending(path: "Contents/marker").path))

    // 所有人可写的包：签名照样有效，装上后组 / 其他人的写权限都去掉
    let loose = work.appending(path: "loose")
    try await Self.shell("/usr/bin/ditto", ["-x", "-k", zip.path, loose.path])
    try await Self.shell("/bin/chmod", ["-R", "go+w", loose.path])
    let looseZip = work.appending(path: "loose.zip")
    try await Self.shell(
      "/usr/bin/ditto",
      ["-c", "-k", "--keepParent", loose.appending(path: "Kitty Tools.app").path, looseZip.path])
    try await Updater.replace(
      target, with: .init(version: version, archive: looseZip, page: Updater.releasesPage))
    let items = try #require(FileManager.default.enumerator(atPath: target.path)).allObjects
    for case let item as String in items + [""] {
      let mode = try #require(
        FileManager.default.attributesOfItem(atPath: target.appending(path: item).path)[
          .posixPermissions] as? Int)
      #expect(mode & 0o022 == 0, "\(item) \(String(mode, radix: 8))")
    }

    // 包里的 App 是个符号链接（指向一份签名有效的同版本）：拒绝——验签验的是链接那头，换上去的却是链接本身（X11 评审）
    try makeOldApp()
    let linkDir = work.appending(path: "link")
    try FileManager.default.createDirectory(at: linkDir, withIntermediateDirectories: true)
    try FileManager.default.createSymbolicLink(
      at: linkDir.appending(path: "Kitty Tools.app"),
      withDestinationURL: loose.appending(path: "Kitty Tools.app"))
    let linkZip = work.appending(path: "link.zip")
    try await Self.shell(
      "/usr/bin/zip",
      ["-q", "-y", "-j", linkZip.path, linkDir.appending(path: "Kitty Tools.app").path])
    await #expect(throws: UpdateError.self) {
      try await Updater.replace(
        target, with: .init(version: version, archive: linkZip, page: Updater.releasesPage))
    }
    #expect(FileManager.default.fileExists(atPath: target.appending(path: "Contents/marker").path))

    // 好包（连构建号一起核）：换上，签名完好；换之前的那份（.before-update）不留
    try makeOldApp()
    try await Updater.replace(
      target,
      with: .init(version: version, archive: zip, page: Updater.releasesPage, build: build))
    #expect(!FileManager.default.fileExists(atPath: target.appending(path: "Contents/marker").path))
    let installed = try #require(
      NSDictionary(contentsOf: target.appending(path: "Contents/Info.plist")))
    #expect(installed["CFBundleShortVersionString"] as? String == version)
    #expect(
      try FileManager.default.contentsOfDirectory(atPath: target.deletingLastPathComponent().path)
        == ["Kitty Tools.app"])
    try await Self.shell(
      "/usr/bin/codesign",
      ["--verify", "--deep", "--strict", "-R", Updater.requirement, target.path])
  }

  private static func shell(_ tool: String, _ arguments: [String]) async throws {
    let process = Process()
    process.executableURL = URL(filePath: tool)
    process.arguments = arguments
    try process.run()
    process.waitUntilExit()
    #expect(process.terminationStatus == 0, "\(tool) \(arguments)")
  }
}
