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
  /// 404 网页）就等另一个。不按秒数判断：全量并跑时主线程会被别的测试占着，所以「稍后才到」的那份只晚 50 毫秒、grace 给足
  @MainActor @Test(.timeLimit(.minutes(5))) func newestManifestAcrossSites() async throws {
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
    #expect(script.contains("+ {summary: $entry.summary, summaryEn: $entry.summaryEn}"))
    // 更新包的名字跟着架构走，和 Updater.archiveSuffix 的两种对得上（PR #21）
    #expect(script.contains("ARCH=\"${ARCH:-arm64}\""))
    #expect(script.contains("ZIP=\"$OUT/${NAME}_${VERSION}_${ARCH}.zip\""))
  }

  @Test func comparesVersionsNumerically() {
    #expect(Updater.isNewer("0.1.10", than: "0.1.9"))
    #expect(Updater.isNewer("0.2.0", than: "0.1.0"))
    #expect(Updater.isNewer("1.0.0", than: "0.9.9"))
    #expect(!Updater.isNewer("0.1.0", than: "0.1.0"))
    #expect(!Updater.isNewer("0.1.0", than: "0.2.0"))
    // 预发布的后缀（产品体检 P1）：同号的正式版比预发布新，后缀按数字比；不同号先比号
    #expect(Updater.isNewer("0.11.0", than: "0.11.0-beta.2"))
    #expect(!Updater.isNewer("0.11.0-beta.2", than: "0.11.0"))
    #expect(Updater.isNewer("0.11.0-beta.10", than: "0.11.0-beta.9"))
    #expect(!Updater.isNewer("0.11.0-beta.1", than: "0.11.0-beta.1"))
    #expect(Updater.isNewer("0.11.0-beta.1", than: "0.10.5"))
    #expect(!Updater.isNewer("0.10.5-beta.1", than: "0.11.0"))
    #expect(Updater.isNewer("0.11.1", than: "0.11.0-rc.1"))
  }

  /// 抢先体验（产品体检 P1）：开着时清单之外再读 API 的列表、连预发布一起挑，和清单那份取新的；列表没读成用清单那份，
  /// 两边都没有才报错。关着时照旧：读到清单就不碰 API，列表里的预发布跳过
  @MainActor @Test func earlyAccessAlsoPicksPrereleases() async throws {
    let sha = String(repeating: "0", count: 64)
    let manifest = Data(
      #"{"version":"0.10.5","url":"https://github.com/YyAdnBug/kitty-tools/releases/download/macos-v0.10.5/K_0.10.5_arm64.zip","sha256":"\#(sha)","page":"https://github.com/YyAdnBug/kitty-tools/releases/tag/macos-v0.10.5"}"#
        .utf8)
    let zip = { (version: String) in
      [("K_\(version)_arm64.zip", "https://github.com/x/y/releases/download/\(version)/b.zip")]
    }
    let list = { (entries: [String]) in Data("[\(entries.joined(separator: ","))]".utf8) }
    let withBeta = list([
      Self.entry(tag: "macos-v0.11.0", assets: zip("0.11.0"), prerelease: true),
      Self.entry(tag: "macos-v0.10.5", assets: zip("0.10.5")),
    ])
    struct Offline: Error {}
    func latest(early: Bool, manifest: Data?, api: (Data, Int)?) async throws -> (
      Updater.Release?, Bool
    ) {
      var askedAPI = false
      let release = try await Updater.latest(earlyAccess: early) { url in
        if url.host() == "api.github.com" {
          askedAPI = true
          guard let api else { throw Offline() }
          return api
        }
        guard let manifest, url.host() == "github.com" else { throw Offline() }
        return (manifest, 200)
      }
      return (release, askedAPI)
    }
    // 开着：预发布 0.11.0 比清单的 0.10.5 新
    let (beta, asked) = try await latest(early: true, manifest: manifest, api: (withBeta, 200))
    #expect(asked && beta?.version == "0.11.0" && beta?.sha256 == nil)
    // 关着：一个字不变（读到清单就不问 API；没清单时列表里的预发布跳过）
    let (stable, askedOff) = try await latest(
      early: false, manifest: manifest, api: (withBeta, 200))
    #expect(!askedOff && stable?.version == "0.10.5" && stable?.sha256 == sha)
    #expect(
      try await latest(early: false, manifest: nil, api: (withBeta, 200)).0?.version == "0.10.5")
    // 开着、预发布比正式版旧（转正之后列表里还挂着的旧预发布）：用清单那份
    let oldBeta = list([
      Self.entry(tag: "macos-v0.10.5-beta.1", assets: zip("0.10.5-beta.1"), prerelease: true)
    ])
    #expect(try await latest(early: true, manifest: manifest, api: (oldBeta, 200)).0?.sha256 == sha)
    // 开着、API 限流 / 连不上 / 解不出来：用清单那份；清单也没有才报错
    for api in [(Data(), 403), nil, (Data("{}".utf8), 200)] as [(Data, Int)?] {
      #expect(try await latest(early: true, manifest: manifest, api: api).0?.version == "0.10.5")
    }
    await #expect(throws: UpdateError.self) {
      try await latest(early: true, manifest: nil, api: (Data(), 429))
    }
    #expect(
      try await latest(early: true, manifest: nil, api: (withBeta, 200)).0?.version == "0.11.0")
    // 列表本身：prereleases 才收预发布，收进来的带着预发布的标记；清单那份是正式版
    #expect(try Updater.release(from: withBeta)?.version == "0.10.5")
    #expect(try Updater.release(from: withBeta, prereleases: true)?.version == "0.11.0")
    #expect(try Updater.release(from: withBeta, prereleases: true)?.prerelease == true)
    #expect(try Updater.release(from: withBeta)?.prerelease == false)
    #expect(Updater.release(fromManifest: manifest)?.prerelease == false)

    // 查的这一阵开关拨了（P1 评审）：这次的结果不算，按新口径再查。开着查到一半关掉 → 正式版，API 只问了第一轮那一次
    var early = true
    var apiCalls = 0
    func settled() async throws -> (Updater.Release?, Bool) {
      apiCalls = 0
      return try await Updater.settledLatest(earlyAccess: { early }) { url in
        if url.host() == "api.github.com" {
          apiCalls += 1
          early.toggle()
          return (withBeta, 200)
        }
        guard url.host() == "github.com" else { throw Offline() }
        return (manifest, 200)
      }
    }
    let (switchedOff, endedOff) = try await settled()
    #expect(switchedOff?.version == "0.10.5" && !endedOff && apiCalls == 1)
    // 没拨：一轮就完（开着的那一轮会把 early 翻掉，这里换个不翻的）
    early = false
    let (plain, endedPlain) = try await Updater.settledLatest(earlyAccess: { false }) { url in
      guard url.host() == "github.com" else { throw Offline() }
      return (manifest, 200)
    }
    #expect(plain?.version == "0.10.5" && !endedPlain)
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

    // 版本号对不上：拒绝，原 App 还在
    try makeOldApp()
    await #expect(throws: UpdateError.self) {
      try await Updater.replace(
        target,
        with: .init(version: version + ".1", archive: zip, page: Updater.releasesPage))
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

    // 好包：换上，签名完好；换之前的那份（.before-update）不留
    try makeOldApp()
    try await Updater.replace(
      target, with: .init(version: version, archive: zip, page: Updater.releasesPage))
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
