// 动画表情包（2026-11-05 用户「所有图标按 URL 加载、缓存在本地」，同日改成「动画表情」「系统表情」两个入口；PLAN §10
// 「功能管理」下的记录）：「动画表情」气泡（AnimatedEmojiPicker）里挑的 Microsoft Fluent Emoji Animated（746 个，默认肤色，
// 存「pack:编号」），第一次用到时下载那个动画、缓存在本机，之后就是动的。对标 Teams、Telegram：动画表情用到时从自己的服务器
// 下载、存在本机。系统表情不走这里（永远系统样子）。
// - 对照表 Resources/emoji-pack.json（每个一条：编号、表情字、分类、CLDR 中文名、关键词；macos/emoji-pack.swift 生成）打进包里；
//   动画文件在本仓库一个单独的 release（tag 写在对照表里，不标 latest：
//   App 内更新只认 macos-v*），一个约 0.2 MB。2026-11-17 起图标格子那 28 个也走这里（原来全打进包里，占 5.7 MB；
//   插件按需下载评估里定的瘦身，PLAN §10「功能管理」下的记录）：包里只带自带的三个状态、三条示例提醒用的和眼睛
//   （StatusEmoji.bundled），其余 22 个第一次用到时同样从这个 release 下（编号见 choiceAliases / packID(forChoice:)，
//   release 上本来就有、和原来包里的是同一份）。
// - 2026-11-25（GitCode 国内分发）：publish-gitcode.sh 把这个 release 原样搬到 GitCode，先从 Updater.Site.preferred 那个站下，
//   没下成换另一个站（下下来的东西照样按不可信输入查，换站不影响）。
// - 缓存在数据目录的 emoji-pack/（<编号>.heics），不备份、不导出、不同步（另一台用到时自己下）；用一次把文件的修改时间碰成现在，
//   超过 50 MB 删最久没用的（启动时、每下好一个之后）。
// - 什么时候下：选上的那个显示到的时候（设置的列表行、详情页的大预览、进入状态屏、全屏提醒；图标格子、气泡里没选的不下）——
//   还没下好、没联网时先垫缩略图，下好了 generation 加一，画它的视图跟着换成动画的静止画面 / 帧。同一个同时只下一次；下不成的
//   这次运行里 10 分钟内不再试，没联网（isOffline）不算：联网后下一次用到就再下。
// - 开关「自动下载动画表情」（Prefs.emojiPackDownloads，默认开，设置 › 状态屏 / 提醒两页各一行、同一个偏好）：关掉就不联网，
//   已经下好的照用。
// - 下下来的东西按不可信输入看：不超过 3 MB、解得出两帧以上、256 × 256 才存（主线程外，@concurrent 第 1 类：图片解码 / 写盘）。
// - 缩略图（96 × 96，「动画表情」弹窗的格子、图标格子里包里没带的那 22 个、还没下好动画时垫着用）：原来 746 张平铺打进包里
//   （2.4 MB，0.11.1 包体积体检）；2026-12-18 起和动画一样放在那个 release 上，拼成一个 emoji-thumbs.pack（拆法见
//   thumbRanges），哪里第一次要缩略图、本机没有就下它（约 2.4 MB，下一次），存成 emoji-pack/emoji-thumbs-<tag>.pack（不算进
//   50 MB 的上限、不删）。没下好、没联网、开关关着时垫系统表情的字（glyph），下好了 generation 加一换成缩略图。

import CoreText
import Foundation
import ImageIO
import OSLog
import Observation
import Synchronization

@MainActor @Observable final class EmojiPack {
  static let shared = EmojiPack()

  /// 每下好一个加一：画自己挑的系统表情的视图读它，下好了跟着重画
  private(set) var generation = 0
  @ObservationIgnored private var loading: [String: Task<Bool?, Never>] = [:]
  @ObservationIgnored private var failedAt: [String: Date] = [:]
  @ObservationIgnored private var thumbsLoading = false
  @ObservationIgnored private var thumbsFailedAt: Date?

  /// 对照表里的一个：编号、表情字（去掉了 U+FE0F）、分类（smileys / people / nature / travel / other）、中文名、搜索用的
  /// 中文 / 英文关键词（Unicode CLDR 的中文注释 + Fluent 的英文）
  nonisolated struct Entry: Decodable, Hashable, Sendable {
    let id: String
    let glyph: String
    let group: String
    let name: String
    let keywords: [String]
  }

  nonisolated struct Catalog: Decodable, Sendable {
    let tag: String
    let emoji: [Entry]
  }

  /// 包里的对照表；读不出来就当没有动画包（只画静态）
  nonisolated static let catalog: Catalog? = Bundle.main.url(
    forResource: "emoji-pack", withExtension: "json"
  )
  .flatMap { try? Data(contentsOf: $0) }
  .flatMap { try? JSONDecoder().decode(Catalog.self, from: $0) }

  nonisolated static let folderName = "emoji-pack"
  nonisolated static let maxCacheBytes = 50 * 1_048_576
  nonisolated static let maxFileBytes = 3 * 1_048_576
  /// 缩略图包：release 上的文件名、整个和一张的上限（现在 2.4 MB、一张最大约 9 KB）
  nonisolated static let thumbsFile = "emoji-thumbs.pack"
  nonisolated static let maxThumbsBytes = 8 * 1_048_576
  nonisolated static let maxThumbBytes = 64 * 1024
  static let retryAfter: TimeInterval = 600
  nonisolated static var folder: URL { AppDelegate.supportDirectory.appending(path: folderName) }

  /// 包里的编号和图标格子那 28 个的 id 不一样的那几个（其余同名）：挑到这几个字时存格子里的 id
  nonisolated static let choiceAliases = [
    "telephone-receiver": "telephone", "busts-in-silhouette": "busts",
    "hourglass-not-done": "hourglass", "person-in-lotus-position": "lotus-position",
  ]

  /// 编号 → 那一条
  nonisolated static let entries: [String: Entry] = Dictionary(
    (catalog?.emoji ?? []).map { ($0.id, $0) }, uniquingKeysWith: { first, _ in first })

  nonisolated static func contains(_ id: String) -> Bool { entries[id] != nil }

  /// 一个编号的名字：中文界面是对照表里的中文名；别的语言从编号推（编号就是 Fluent 的英文名 grinning-face →
  /// 「Grinning face」：连字符换空格、首字母大写），对照表一个字不改
  nonisolated static func name(_ id: String) -> String? {
    guard let entry = entries[id] else { return nil }
    return InterfaceLanguage.isEnglish ? englishName(entry.id) : entry.name
  }

  nonisolated static func englishName(_ id: String) -> String {
    let words = id.replacingOccurrences(of: "-", with: " ")
    return words.prefix(1).uppercased() + words.dropFirst()
  }

  /// 小缩略图（缩略图包里的，96 × 96）：还没下好动画时垫着用（一次一张，在主线程上现解约 3–5 ms）。解好画进位图再缓存
  /// （ImageIO 给的 HEIC 每画一次重解一次，同 StatusEmoji.bitmap 的注释）。本机还没有缩略图包：去下（开关开着时），先给系统表情的字
  static func thumbnail(_ id: String) -> CGImage? {
    guard contains(id) else { return nil }
    if let cached = thumbnails.object(forKey: id as NSString) { return cached }
    if let image = decodeThumbnail(id) {
      thumbnails.setObject(image, forKey: id as NSString)
      return image
    }
    Task { await shared.fetchThumbs() }
    if let cached = glyphs.object(forKey: id as NSString) { return cached }
    guard let image = glyphImage(id) else { return nil }
    glyphs.setObject(image, forKey: id as NSString)
    return image
  }

  /// 缓存里已经解好的（没有就 nil，不解）：气泡的格子一出来先拿它，再开过一次就不闪
  static func cachedThumbnail(_ id: String) -> CGImage? {
    thumbnails.object(forKey: id as NSString) ?? glyphs.object(forKey: id as NSString)
  }

  /// 气泡的格子用：缓存里有就直接给，没有在主线程外解（@concurrent 第 1 类：图片解码），一开气泡几十格不卡主线程
  static func loadThumbnail(_ id: String) async -> CGImage? {
    guard contains(id) else { return nil }
    if let cached = thumbnails.object(forKey: id as NSString) { return cached }
    if let image = await decodeThumbnailInBackground(id) {
      thumbnails.setObject(image, forKey: id as NSString)
      return image
    }
    Task { await shared.fetchThumbs() }
    if let cached = glyphs.object(forKey: id as NSString) { return cached }
    guard let image = await glyphInBackground(id) else { return nil }
    glyphs.setObject(image, forKey: id as NSString)
    return image
  }

  @concurrent nonisolated private static func decodeThumbnailInBackground(_ id: String) async
    -> CGImage?
  { decodeThumbnail(id) }

  @concurrent nonisolated private static func glyphInBackground(_ id: String) async -> CGImage? {
    glyphImage(id)
  }

  nonisolated private static func decodeThumbnail(_ id: String) -> CGImage? {
    guard let thumbs = loadedThumbs(), let range = thumbs.ranges[id],
      let source = CGImageSourceCreateWithData(thumbs.data.subdata(in: range) as CFData, nil)
    else { return nil }
    return StatusEmoji.bitmap(source, 0)
  }

  /// 缩略图包还没有时垫的：系统表情的字画成 96 × 96（同一个表情，样子是系统的）。nonisolated：主线程外画（CoreText 画进
  /// 自己的位图，不碰 AppKit）
  nonisolated static func glyphImage(_ id: String) -> CGImage? {
    let side = 96
    guard let glyph = entries[id]?.glyph,
      let context = CGContext(
        data: nil, width: side, height: side, bitsPerComponent: 8, bytesPerRow: 0,
        space: CGColorSpace(name: CGColorSpace.sRGB) ?? CGColorSpaceCreateDeviceRGB(),
        bitmapInfo: CGImageAlphaInfo.premultipliedFirst.rawValue
          | CGBitmapInfo.byteOrder32Little.rawValue)
    else { return nil }
    let font = CTFontCreateWithName("AppleColorEmoji" as CFString, CGFloat(side) * 0.8, nil)
    let line = CTLineCreateWithAttributedString(
      NSAttributedString(
        string: glyph, attributes: [NSAttributedString.Key(kCTFontAttributeName as String): font]))
    let bounds = CTLineGetBoundsWithOptions(line, .useGlyphPathBounds)
    let box = bounds.isEmpty ? CTLineGetBoundsWithOptions(line, []) : bounds
    context.textPosition = CGPoint(
      x: (CGFloat(side) - box.width) / 2 - box.minX, y: (CGFloat(side) - box.height) / 2 - box.minY)
    CTLineDraw(line, context)
    return context.makeImage()
  }

  /// 解好的一张约 36 KB：最多留 300 张（约 11 MB），内存吃紧时系统自己清
  private static let thumbnails: NSCache<NSString, CGImage> = {
    let cache = NSCache<NSString, CGImage>()
    cache.countLimit = 300
    return cache
  }()

  /// 缩略图包到之前垫的字，和 thumbnails 分开放：包到了不用清，thumbnail 先找真的缩略图
  private static let glyphs: NSCache<NSString, CGImage> = {
    let cache = NSCache<NSString, CGImage>()
    cache.countLimit = 300
    return cache
  }()

  // MARK: 缩略图包

  /// 拆开的缩略图包：整个文件（映射着读）和每个编号那一张的范围
  nonisolated struct Thumbs: Sendable {
    let data: Data
    let ranges: [String: Range<Int>]
  }

  /// 读过一次本机的缩略图包没有（没有就不再每张都去开文件）、读到的包；下好了直接换上。主线程和解图的线程都读它
  nonisolated private static let thumbs = Mutex<(checked: Bool, pack: Thumbs?)>((false, nil))

  /// 本机缓存的那份（按对照表的 tag 认：换了对照表就是另一个文件）
  nonisolated static var thumbsURL: URL? {
    catalog.map { folder.appending(path: "emoji-thumbs-\($0.tag).pack") }
  }

  nonisolated static func loadedThumbs() -> Thumbs? {
    thumbs.withLock { state in
      if !state.checked {
        state.checked = true
        state.pack = thumbsURL.flatMap { try? Data(contentsOf: $0, options: .mappedIfSafe) }
          .flatMap { thumbsPack($0) }
      }
      return state.pack
    }
  }

  /// 缩略图包拆成每个编号的那一张（纯函数）：拆不开、条数和对照表对不上是 nil
  nonisolated static func thumbsPack(_ data: Data, ids: [String]? = catalog?.emoji.map(\.id))
    -> Thumbs?
  {
    guard let ids, let ranges = thumbRanges(data, count: ids.count) else { return nil }
    return Thumbs(
      data: data, ranges: Dictionary(zip(ids, ranges), uniquingKeysWith: { first, _ in first }))
  }

  /// 拆法（纯函数）：对照表的顺序，每张前面 4 字节大端长度、后面是那张 HEIC 原样。整个超上限、一张是空的或超上限、长度越界、
  /// 尾巴上多出零头、张数不是 count 都是 nil
  nonisolated static func thumbRanges(_ data: Data, count: Int) -> [Range<Int>]? {
    guard data.count <= maxThumbsBytes else { return nil }
    var ranges: [Range<Int>] = []
    var offset = data.startIndex
    while offset < data.endIndex {
      guard data.endIndex - offset >= 4, ranges.count < count else { return nil }
      let length = data[offset..<offset + 4].reduce(0) { $0 << 8 | Int($1) }
      let start = offset + 4
      guard length > 0, length <= maxThumbBytes, data.endIndex - start >= length else { return nil }
      ranges.append(start..<start + length)
      offset = start + length
    }
    return ranges.count == count ? ranges : nil
  }

  /// 要缩略图、本机还没有包：下它（开关开着、没在下、上次没下成过了 10 分钟）。下好了 generation 加一，画缩略图的视图跟着换
  func fetchThumbs() async {
    guard let catalog = Self.catalog, Self.loadedThumbs() == nil, Self.isEnabled, !thumbsLoading
    else { return }
    if let failed = thumbsFailedAt, Date.now.timeIntervalSince(failed) < Self.retryAfter { return }
    thumbsLoading = true
    let result = await Self.download(
      Self.thumbsFile, tag: catalog.tag, limit: Self.maxThumbsBytes, store: Self.storeThumbs)
    thumbsLoading = false
    if result == true {
      generation += 1
    } else if result == false {
      thumbsFailedAt = .now  // 没联网（nil）不记：联网后下一次要缩略图就再下
    }
  }

  /// 查过再存、再换上（主线程外：每张看一眼文件头，@concurrent 第 1 类）。每张都得是 96 × 96 的一张图
  @concurrent nonisolated static func storeThumbs(_ data: Data) async -> Bool {
    guard let pack = thumbsPack(data), let url = thumbsURL,
      pack.ranges.values.allSatisfy({ isThumbnail(data.subdata(in: $0)) })
    else { return false }
    do {
      try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
      try data.write(to: url, options: .atomic)
    } catch {
      return false
    }
    thumbs.withLock { $0 = (true, pack) }
    return true
  }

  /// 一张缩略图是不是 96 × 96 的一张图（纯函数，只读文件头、不解）
  nonisolated static func isThumbnail(_ data: Data) -> Bool {
    guard let source = CGImageSourceCreateWithData(data as CFData, nil),
      CGImageSourceGetCount(source) == 1,
      let properties = CGImageSourceCopyPropertiesAtIndex(source, 0, nil) as? [CFString: Any]
    else { return false }
    return properties[kCGImagePropertyPixelWidth] as? Int == 96
      && properties[kCGImagePropertyPixelHeight] as? Int == 96
  }

  /// 「动画表情」弹窗里搜（纯函数）：空格分开的词都要对上中文名、关键词或表情字本身（不分大小写）；没写词就是全部
  nonisolated static func search(_ query: String, in list: [Entry]) -> [Entry] {
    // 对照表里的字去掉了 U+FE0F；系统表情面板插进来的「❤️」带着它
    let words = query.replacingOccurrences(of: "\u{FE0F}", with: "").lowercased()
      .split(whereSeparator: \.isWhitespace).map(String.init)
    guard !words.isEmpty else { return list }
    return list.filter { entry in
      let haystack = ([entry.name, entry.glyph] + entry.keywords).map { $0.lowercased() }
      return words.allSatisfy { word in haystack.contains { $0.contains(word) } }
    }
  }

  /// 动画包的编号如果是图标格子那 28 个之一，格子里的 id
  nonisolated static func choiceID(for packID: String) -> String? {
    let id = choiceAliases[packID] ?? packID
    return StatusEmoji.ids.contains(id) ? id : nil
  }

  /// 图标格子里一个 id 在动画包里的编号（反查 choiceAliases，其余同名）
  nonisolated static func packID(forChoice id: String) -> String {
    choiceAliases.first { $0.value == id }?.key ?? id
  }

  /// 缓存里的那个文件（下好了才有）
  nonisolated static func cachedURL(_ packID: String) -> URL? {
    let url = folder.appending(path: packID + ".heics")
    return FileManager.default.fileExists(atPath: url.path) ? url : nil
  }

  /// 开关开着才联网。单测宿主（就是 Dev 版）里一律不下：不往 Dev 版的数据目录里写、不联网
  static var isEnabled: Bool {
    ProcessInfo.processInfo.environment["XCTestConfigurationFilePath"] == nil
      && UserDefaults.standard.object(forKey: Prefs.emojiPackDownloads) as? Bool ?? true
  }

  /// 下载用的会话：不进系统的网址缓存（文件自己存一份就够了）
  private static let session = URLSession(configuration: .ephemeral)

  /// 这个表情要用到了：包里没带它的动画（StatusEmoji.downloadID：格子里包里没带的、「pack:编号」）、还没下好、开关开着，
  /// 就下它。下好了（或本来就有）是 true；包里带着的是 false
  @discardableResult func fetch(_ symbol: String) async -> Bool {
    guard let catalog = Self.catalog, let id = StatusEmoji.downloadID(symbol), Self.contains(id)
    else { return false }
    if let url = Self.cachedURL(id) {
      try? FileManager.default.setAttributes([.modificationDate: Date.now], ofItemAtPath: url.path)
      return true
    }
    guard Self.isEnabled else { return false }
    if let failed = failedAt[id], Date.now.timeIntervalSince(failed) < Self.retryAfter {
      return false
    }
    if let running = loading[id] { return await running.value == true }
    let task = Task {
      await Self.download(
        id + ".heics", tag: catalog.tag, limit: Self.maxFileBytes,
        store: { await Self.store($0, as: id) })
    }
    loading[id] = task
    let result = await task.value
    loading[id] = nil
    if result == true {
      generation += 1
      await Self.trim()
    } else if result == false {
      failedAt[id] = .now  // 没联网（nil）不记：联网后下一次用到就再下
    }
    return result == true
  }

  /// 本仓库那个 release 里的文件，site 那个站上的（GitCode 上是 publish-gitcode.sh 搬过去的同一份）；设了本机测试服务器
  /// （Prefs.emojiPackTestServer，发表情包之前试用）时是那里的
  nonisolated static func remoteURL(
    _ file: String, tag: String, site: Updater.Site = .github,
    testServer: String? = UserDefaults.standard.string(forKey: Prefs.emojiPackTestServer)
  ) -> URL? {
    if let testServer, let base = URL(string: testServer), base.scheme == "http",
      ["127.0.0.1", "localhost"].contains(base.host())
    {
      return base.appending(path: file)
    }
    return URL(string: site.base + "releases/download/\(tag)/\(file)")
  }

  /// 先从上一次更新清单先回来的那个站下（国内是 GitCode，Updater.Site.preferred），没下成换另一个站；从另一个站下成了就记下它。
  /// 下好、store 查过存好是 true；没下成是 false；没联网是 nil（fetch 不记失败时间；换站也没用）
  private static func download(
    _ file: String, tag: String, limit: Int, store: @escaping @Sendable (Data) async -> Bool
  ) async -> Bool? {
    let first = Updater.Site.preferred
    guard let url = remoteURL(file, tag: tag, site: first) else { return false }
    let result = await download(file, from: url, limit: limit, store: store)
    guard result == false, let other = remoteURL(file, tag: tag, site: first.other), other != url
    else { return result }
    let retried = await download(file, from: other, limit: limit, store: store)
    if retried == true { Updater.Site.remember(first.other) }
    return retried
  }

  private static func download(
    _ id: String, from url: URL, limit: Int, store: @Sendable (Data) async -> Bool
  ) async -> Bool? {
    let request = URLRequest(
      url: url, cachePolicy: .reloadIgnoringLocalCacheData, timeoutInterval: 20)
    let data: Data
    let response: URLResponse
    do {
      (data, response) = try await session.data(for: request)
    } catch {
      Log.statusScreen.error("动画表情没下成：\(id)")
      return isOffline(error) ? nil : false
    }
    guard (response as? HTTPURLResponse)?.statusCode == 200,
      response.expectedContentLength <= Int64(limit), data.count <= limit
    else {
      Log.statusScreen.error("动画表情没下成：\(id)")
      return false
    }
    return await store(data)
  }

  /// 是不是没联网这一类（纯函数）：是的话不算这个表情下不成——不等 10 分钟，联网后下一次用到就再下
  nonisolated static func isOffline(_ error: any Error) -> Bool {
    guard let code = (error as? URLError)?.code else { return false }
    return [.notConnectedToInternet, .networkConnectionLost, .dataNotAllowed].contains(code)
  }

  /// 查过再存（先写临时名再换过去：写到一半的不会被当成好的）
  @concurrent nonisolated static func store(_ data: Data, as id: String) async -> Bool {
    guard isPlayable(data) else { return false }
    let target = folder.appending(path: id + ".heics")
    do {
      try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
      try data.write(to: target, options: .atomic)
      return true
    } catch {
      return false
    }
  }

  /// 下下来的是不是能放的动画（纯函数）：不太大、两帧以上、256 × 256
  nonisolated static func isPlayable(_ data: Data) -> Bool {
    guard data.count <= maxFileBytes,
      let source = CGImageSourceCreateWithData(data as CFData, nil),
      CGImageSourceGetCount(source) > 1,
      let properties = CGImageSourceCopyPropertiesAtIndex(source, 0, nil) as? [CFString: Any]
    else { return false }
    return properties[kCGImagePropertyPixelWidth] as? Int == 256
      && properties[kCGImagePropertyPixelHeight] as? Int == 256
  }

  // MARK: 缓存上限

  nonisolated struct CachedFile: Equatable, Sendable {
    let name: String
    let bytes: Int
    let usedAt: Date
  }

  /// 超过上限时删哪些（纯函数）：从最久没用的删起，删到不超过为止
  nonisolated static func overflow(_ files: [CachedFile], limit: Int) -> [String] {
    var total = files.reduce(0) { $0 + $1.bytes }
    var doomed: [String] = []
    for file in files.sorted(by: { $0.usedAt < $1.usedAt }) where total > limit {
      doomed.append(file.name)
      total -= file.bytes
    }
    return doomed
  }

  /// 把缓存收到上限以内（启动时、每下好一个之后；主线程外列目录、删文件）
  @concurrent nonisolated static func trim() async {
    let keys: [URLResourceKey] = [.fileSizeKey, .contentModificationDateKey]
    let urls =
      (try? FileManager.default.contentsOfDirectory(
        at: folder, includingPropertiesForKeys: keys, options: .skipsHiddenFiles)) ?? []
    let files = urls.filter { $0.pathExtension == "heics" }.compactMap { url -> CachedFile? in
      guard let values = try? url.resourceValues(forKeys: Set(keys)) else { return nil }
      return CachedFile(
        name: url.lastPathComponent, bytes: values.fileSize ?? 0,
        usedAt: values.contentModificationDate ?? .distantPast)
    }
    for name in overflow(files, limit: maxCacheBytes) {
      try? FileManager.default.removeItem(at: folder.appending(path: name))
    }
  }
}
