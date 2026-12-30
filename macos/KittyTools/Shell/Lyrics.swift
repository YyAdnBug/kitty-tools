// 正在播放的歌词（2026-12-30，用户点的五项之一；设置 › 刘海岛 › 正在播放「歌词」，默认不显示）：换歌后到 lrclib.net（免费、
// 不用注册的歌词库）查带时间的歌词，播放卡片上画正在唱的这一句和下一句，或者一直垂在刘海下面（Island.glance）。
// - **歌名、艺人、专辑、时长会发给 lrclib.net**：所以默认不显示、设置里写明、导入时说一声（SettingsArchive.privacyLosses）。
//   浏览器里放的一律不查（标题是网页的，可能是私事），没有艺人、30 秒以内、15 分钟以上的（提示音、播客）也不查。
// - 宁可没有，不放别人的词：时长差 3 秒以上的不要（同一首的现场版、MV 版词一样、时间不一样），「Track 7 · Unknown Artist」
//   这种认不出是哪首的不问（Atoll #765 #963）。没有时间的词不要——不知道唱到哪。
// - 一首只问一次（查到的、没有的都记着，到退出为止）；换歌停 0.6 秒再问（连着切歌、歌名和时长分几步到）；服务器说忙（429 / 503）
//   就照它说的歇着。
// 播到哪由 NowPlaying.position 算；这里只有取词、解析、挑哪一句（纯函数，LyricsTests）。
// ponytail: 只记在内存里、只有 lrclib 一家（中文歌少一些）；网易云没有公开接口，等用户要了再说。

import Foundation

nonisolated enum Lyrics {
  /// 在哪显示（Prefs.islandLyrics 的 rawValue）
  enum Place: String, CaseIterable {
    case off, card, always
  }

  /// 一句：从第几秒开始唱；text 是空的 = 这一段没有词（间奏）
  struct Line: Equatable, Sendable {
    var at: Double
    var text: String
  }

  /// 拿什么去问
  struct Query: Hashable, Sendable {
    var title: String
    var artist: String
    var album: String?
    var duration: Double
  }

  /// 提前多少秒换到下一句：字糊着进来要约 0.3 秒，等到点才换看着总慢半拍
  static let lead = 0.25
  /// 时长差多少秒以内才算同一个录音
  static let tolerance = 3.0
  static let maxLines = 500
  /// 一份词最多看这么多字（平常几千；解析在主线程）
  static let maxText = 60_000
  /// 回来的 JSON 最多收这么大（搜索一次最多 20 条、每条带三份词，平常 200–400 KB）
  static let maxBytes = 4 << 20

  // MARK: 该不该问、问什么

  /// 这一首拿什么去问；不该问的是 nil（文件头写了哪些）
  static func query(
    title: String, artist: String?, album: String?, duration: Double?, fromBrowser: Bool
  ) -> Query? {
    let title = title.trimmingCharacters(in: .whitespacesAndNewlines)
    let artist = artist?.trimmingCharacters(in: .whitespacesAndNewlines) ?? ""
    guard !fromBrowser, !title.isEmpty, !artist.isEmpty, let duration,
      (30...900).contains(duration),
      !namesNoSong(title: title, artist: artist)
    else { return nil }
    return Query(
      title: title, artist: artist, album: album.flatMap { $0.isEmpty ? nil : $0 },
      duration: duration)
  }

  /// 没打标签的文件：艺人是「未知」，或者歌名只是第几轨——全世界没认出来的盘都叫这个名字，查到的一定是别人的词
  static func namesNoSong(title: String, artist: String) -> Bool {
    let unknown = ["unknown", "unknown artist", "未知", "未知艺人", "未知艺术家", "未知歌手"]
    if unknown.contains(artist.lowercased()) { return true }
    return title.wholeMatch(of: /(?i)(audio ?)?(track|untitled|音轨|曲目)[ _]*\d+/) != nil
  }

  // MARK: 取

  struct Busy: Error {
    var seconds: Double
  }

  /// lrclib 的一条（别的字段不看）
  struct Record: Decodable {
    var trackName: String?
    var duration: Double?
    var syncedLyrics: String?
  }

  private static let session: URLSession = {
    let configuration = URLSessionConfiguration.ephemeral
    configuration.httpShouldSetCookies = false
    configuration.timeoutIntervalForRequest = 10
    configuration.timeoutIntervalForResource = 20
    return URLSession(configuration: configuration)
  }()

  /// 先按歌名 + 艺人 + 专辑 + 时长问准的；没有（或者那一条没有时间）再搜一遍、按时长挑。没有词的是空的；网络出错、服务器忙抛出来
  static func fetch(_ query: Query) async throws -> [Line] {
    var items = [
      URLQueryItem(name: "track_name", value: query.title),
      URLQueryItem(name: "artist_name", value: query.artist),
      URLQueryItem(name: "duration", value: "\(Int(query.duration.rounded()))"),
    ]
    if let album = query.album { items.append(URLQueryItem(name: "album_name", value: album)) }
    if let data = try await get("get", items),
      let record = try? JSONDecoder().decode(Record.self, from: data),
      let best = pick([record], for: query)
    {
      return best
    }
    try await Task.sleep(for: .milliseconds(300))
    let search = [
      URLQueryItem(name: "track_name", value: plain(query.title)),
      URLQueryItem(name: "artist_name", value: query.artist),
    ]
    guard let data = try await get("search", search),
      let records = try? JSONDecoder().decode([Record].self, from: data)
    else { return [] }
    return pick(records, for: query) ?? []
  }

  static func url(_ path: String, _ items: [URLQueryItem]) -> URL? {
    var parts = URLComponents(string: "https://lrclib.net/api/\(path)")
    parts?.queryItems = items
    // URLComponents 不编「+」，服务器会当成空格
    let query = parts?.percentEncodedQuery?.replacing("+", with: "%2B")
    parts?.percentEncodedQuery = query
    return parts?.url
  }

  /// 没有这一首（404）是 nil
  private static func get(_ path: String, _ items: [URLQueryItem]) async throws -> Data? {
    guard let url = url(path, items) else { return nil }
    var request = URLRequest(url: url)
    // 它要求写明是哪个程序、主页在哪
    let version = Bundle.main.object(forInfoDictionaryKey: "CFBundleShortVersionString") as? String
    request.setValue(
      "KittyTools/\(version ?? "0") (https://github.com/YyAdnBug/kitty-tools)",
      forHTTPHeaderField: "User-Agent")
    let (data, response) = try await session.data(for: request)
    let http = response as? HTTPURLResponse
    switch http?.statusCode {
    case 200: return data.count <= maxBytes ? data : nil
    case 404: return nil
    case 429, 503: throw Busy(seconds: rest(http?.value(forHTTPHeaderField: "Retry-After")))
    default: throw URLError(.badServerResponse)
    }
  }

  /// 服务器说歇多久（秒）：没说、说得不像话时按一分钟，最多一小时
  static func rest(_ header: String?) -> Double {
    guard let seconds = header.flatMap(Double.init), seconds.isFinite, seconds > 0 else {
      return 60
    }
    return min(seconds + 1, 3600)
  }

  /// 歌名后面的附注（(feat. …)、（Live）、- Remastered 2011）搜的时候去掉；整个都是附注的原样
  static func plain(_ title: String) -> String {
    // 搜索结果里的歌名是外来的、可能长得离谱：正则碰到一长串空格按平方涨
    let title = String(title.prefix(300))
    let cut = title.replacing(/\s*[(（\[【].*$/, with: "").replacing(/\s+-\s+.*$/, with: "")
      .trimmingCharacters(in: .whitespaces)
    return cut.isEmpty ? title : cut
  }

  /// 挑一条：有时间的、时长差 3 秒以内的、歌名对得上的，取时长最近的。一条都没有是 nil
  static func pick(_ records: [Record], for query: Query) -> [Line]? {
    let wanted = key(plain(query.title))
    let gap = { (record: Record) in abs((record.duration ?? .infinity) - query.duration) }
    return records.filter { record in
      let name = key(plain(record.trackName ?? ""))
      return gap(record) <= tolerance && !name.isEmpty
        && (name.contains(wanted) || wanted.contains(name))
    }
    .sorted { gap($0) < gap($1) }
    .firstNonNil { record in
      let lines = parse(record.syncedLyrics ?? "")
      return lines.contains { !$0.text.isEmpty } ? lines : nil
    }
  }

  /// 比歌名用：只留字和数字、不分大小写、全角半角、繁简
  private static func key(_ title: String) -> String {
    let folded = title.folding(
      options: [.caseInsensitive, .widthInsensitive, .diacriticInsensitive], locale: nil)
    let simple = folded.applyingTransform(StringTransform("Hant-Hans"), reverse: false) ?? folded
    return simple.filter { $0.isLetter || $0.isNumber }
  }

  // MARK: 解析、挑哪一句

  /// 解 LRC：一行可以有几个时间（副歌），[offset:±毫秒] 正的是提前；[ar:…] 这类说明不要，行里逐字的 <mm:ss.xx> 去掉。
  /// 外来的字：一句最多 200 个字、最多 maxLines 句，控制字符去掉
  static func parse(_ text: String) -> [Line] {
    var lines: [Line] = []
    var offset = 0.0
    let stamp = /\[(\d{1,3}):(\d{1,2}(?:[.:]\d{1,3})?)\]/
    for raw in text.prefix(maxText).split(whereSeparator: \.isNewline) {
      var rest = raw[...]
      if let tag = raw.firstMatch(of: /^\s*\[offset:\s*([+-]?\d{1,6})\s*\]/) {
        offset = (Double(tag.1) ?? 0) / 1000
        continue
      }
      var times: [Double] = []
      while let match = rest.trimmingPrefix(while: \.isWhitespace).prefixMatch(of: stamp) {
        let seconds = Double(match.2.replacing(":", with: ".")) ?? 0
        times.append((Double(match.1) ?? 0) * 60 + seconds)
        rest = rest.trimmingPrefix(while: \.isWhitespace)[match.range.upperBound...]
      }
      guard !times.isEmpty else { continue }
      let words = rest.replacing(/<\d{1,3}:\d{1,2}(?:[.:]\d{1,3})?>/, with: "")
        .filter { !$0.unicodeScalars.contains { $0.properties.generalCategory == .control } }
        .trimmingCharacters(in: .whitespaces)
      lines += times.map { Line(at: $0, text: String(words.prefix(200))) }
      if lines.count >= maxLines { break }
    }
    let sorted = lines.prefix(maxLines).map { Line(at: max($0.at - offset, 0), text: $0.text) }
      .sorted { $0.at < $1.at }
    // 空行是间奏。短的不算（上一句接着留着）：不然刘海下面那一条收一下又弹出来（Atoll #828）
    return sorted.enumerated().filter { index, line in
      !line.text.isEmpty || index + 1 >= sorted.count || sorted[index + 1].at - line.at >= 5
    }.map(\.element)
  }

  /// 播到 position 时正唱着第几句（提前 lead 换）；还没开始唱是 nil
  static func index(in lines: [Line], at position: Double) -> Int? {
    lines.lastIndex { $0.at <= position + lead }
  }

  /// 从 now 起每一句换上来的时刻（TimelineView 只在这些时刻重画）：暂停、缓冲、没有进度时一次都不用
  static func changes(in lines: [Line], of snapshot: NowPlayingSnapshot, after now: Date) -> [Date]
  {
    guard snapshot.isPlaying, snapshot.rate > 0,
      let position = NowPlaying.position(snapshot, at: now)
    else { return [] }
    return lines.map { ($0.at - lead - position) / snapshot.rate }.filter { $0 > 0 }
      .map { now + $0 }
  }
}

/// 换了歌去取词：同一首只取一次，取到了告诉 NowPlaying。fetch 单测里换成假的
@MainActor final class LyricsLoader {
  /// 现在这一首的词；没取到、没有是空的
  private(set) var lines: [Lyrics.Line] = []
  var onLoad: () -> Void = {}
  private let settle: Duration
  private let fetch: (Lyrics.Query) async throws -> [Lyrics.Line]
  private var query: Lyrics.Query?
  private var known: [Lyrics.Query: [Lyrics.Line]] = [:]
  private var loading: Task<Void, Never>?
  /// 服务器说忙：到这一刻之前不问
  private var quietUntil: ContinuousClock.Instant?

  init(
    settle: Duration = .milliseconds(600),
    fetch: @escaping (Lyrics.Query) async throws -> [Lyrics.Line] = Lyrics.fetch
  ) {
    self.settle = settle
    self.fetch = fetch
  }

  /// 现在要的是这一首（nil = 不要）：和上次一样的不动
  func want(_ next: Lyrics.Query?) {
    guard next != query else { return }
    query = next
    loading?.cancel()
    lines = next.flatMap { known[$0] } ?? []
    guard let next, known[next] == nil else { return }
    loading = Task { [weak self, settle, fetch] in
      try? await Task.sleep(for: settle)
      if let until = self?.quietUntil { try? await Task.sleep(until: until) }
      guard !Task.isCancelled else { return }
      do {
        let found = try await fetch(next)
        guard let self, !Task.isCancelled else { return }
        // ponytail: 记满 100 首整个清掉，不分先后
        if self.known.count >= 100 { self.known = [:] }
        self.known[next] = found
        self.lines = found
        Log.island.info("歌词：\(found.isEmpty ? "没有" : "查到 \(found.count) 句")")
        if !found.isEmpty { self.onLoad() }
      } catch let busy as Lyrics.Busy {
        self?.quietUntil = .now + .seconds(busy.seconds)
        Log.island.warning("歌词：服务器忙，歇 \(Int(busy.seconds)) 秒")
      } catch {
        // 换歌取消的不算没取到
        if !Task.isCancelled { Log.island.warning("歌词没取到：\(Log.reason(error))") }
      }
    }
  }
}
