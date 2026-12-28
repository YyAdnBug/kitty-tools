// 启动器的浏览器书签（第 12 批起各家都读，浏览器表在 Browsers）：只读装了、书签开关开着的；同一网址只留一条。
// - Chromium 系：各配置（数据目录本身、Default、Profile N）读两个文件：Bookmarks（本机书签）和 AccountBookmarks
//   （登录 Google 账号后存在账号里的书签，新版 Chrome 把书签挪到这里后 Bookmarks 可能是空的），格式相同的 JSON。
// - Safari：~/Library/Safari/Bookmarks.plist（二进制 plist），要完全磁盘访问权限。
// - Firefox：书签在 places.sqlite 里，和浏览历史一起由 BrowserHistory 进程外读（库被 Firefox 锁着、改得很勤），这里取它
//   读好的。
// 按浏览器缓存解析结果，文件修改时间变了才重读；开关只决定列哪几家（修旧版 30 秒内不看开关，§11 #40）。呼出启动器时在主线程外
// 重读、转成行（refresh），搜的时候只拿现成的（items）。
// 设置 › 启动器每个开关下写读到了几条 / 没找到书签文件 / 要哪一项授权 +「去授权」（体检 B39），用的是同一份缓存。
// 系统不让读的（Safari；macOS 27 起还有 Chrome 这几家）读失败、不弹框，不缓存，授权后下次就读得到。

import AppKit

enum Bookmarks {
  typealias Bookmark = (title: String, url: String)

  /// 每家浏览器解析出来的书签（同一家里网址去重），按它那几个文件的签名缓存（读失败的不缓存，下次再试）
  private static var parsed: [String: (signature: String, bookmarks: [Bookmark])] = [:]
  private static var cache: (signature: String, items: [LauncherItem]) = ("", [])

  /// 上次 refresh 时系统不让读的几家（启动器里「允许读取 X 书签」那一行）
  private(set) static var denied: [Browsers.Browser] = []

  /// 开着且装着的浏览器的全部书签（refresh 读好的那份，不碰文件）
  static func items() -> [LauncherItem] { cache.items }

  /// 哪一家的文件变了就重读，再把几家合成行（跨浏览器同一网址只留一条）；返回换没换上新的。没装的不搜：卸载后书签文件通常还在。
  /// 读文件、解析、汉字转拼音都在主线程外：原来在搜索那一下里做，几千条书签第一次卡 0.3–0.9 秒（对标排查 scripts-A4）。
  /// 单测传要读的几家和假的数据目录，不碰偏好和全局的 Browsers.home
  static func refresh(
    from browsers: [Browsers.Browser] = Browsers.bookmarkBrowsers(),
    root: (Browsers.Browser) -> URL = { Browsers.root(of: $0) }
  ) async -> Bool {
    let sources = browsers.map { source(of: $0, root: root($0)) }
    var lists: [(browser: String, bookmarks: [Bookmark])] = []
    var signatures: [String] = []
    var denied: [Browsers.Browser] = []
    for (browser, source) in zip(browsers, sources) {
      var (bookmarks, signature) = (source.known ?? [], source.signature)
      // Firefox 的是 BrowserHistory 上一次读的结果
      var failure = browser.format == .firefox ? status(of: browser) : nil
      if source.known == nil {
        let loaded =
          source.files.isEmpty
          ? ([], Browsers.missing(browser, in: root(browser)))
          : await loadInBackground(source.files, isSafari: browser.format == .safari)
        (bookmarks, failure) = loaded
        // 没读成的：签名留空、不缓存，授权后再读得到（见 read）
        if failure == nil {
          parsed[browser.id] = (signature, bookmarks)
        } else {
          signature = ""
        }
      }
      if failure == .needsAccess { denied.append(browser) }
      lists.append((browser.name, bookmarks))
      signatures.append("\(browser.id):" + signature)
    }
    if denied != Self.denied, !denied.isEmpty {
      Log.launcher.warning("系统不让读浏览器数据：\(denied.map(\.id).joined(separator: "、"))")
    }
    Self.denied = denied
    let signature = signatures.joined(separator: "\n\n")
    guard signature != cache.signature else { return false }
    cache = (signature, await rows(lists))
    return true
  }

  @concurrent private nonisolated static func rows(
    _ lists: [(browser: String, bookmarks: [Bookmark])]
  ) async -> [LauncherItem] {
    var seen = Set<String>()
    return lists.flatMap { list in
      list.bookmarks.filter { seen.insert($0.url).inserted }
        .map { item($0, browser: list.browser) }
    }
  }

  @concurrent private nonisolated static func loadInBackground(_ files: [URL], isSafari: Bool)
    async -> (bookmarks: [Bookmark], failure: Browsers.Status?)
  {
    load(files, isSafari: isSafari)
  }

  /// 一家的书签在哪几个文件里、签名（文件的修改时间）、已经读好的（没读过、文件变了是 nil）。Firefox 取 BrowserHistory 读好的
  private static func source(of browser: Browsers.Browser, root: URL)
    -> (files: [URL], signature: String, known: [Bookmark]?)
  {
    if browser.format == .firefox {
      let source = BrowserHistory.Source(browser: browser, kind: .firefoxBookmarks)
      return (
        [], BrowserHistory.shared.signature(source),
        BrowserHistory.shared.pages(source).map { ($0.title, $0.url) }
      )
    }
    let files = Browsers.files(
      named: browser.format == .safari ? ["Bookmarks.plist"] : ["Bookmarks", "AccountBookmarks"],
      of: browser, in: root)
    let signature = files.map { url in
      let modified =
        (try? url.resourceValues(forKeys: [.contentModificationDateKey]))?
        .contentModificationDate?.timeIntervalSinceReferenceDate ?? 0
      return "\(url.path)@\(modified)"
    }.joined(separator: "\n")
    let cached = parsed[browser.id]
    return (files, signature, cached?.signature == signature ? cached?.bookmarks : nil)
  }

  /// 一家读成什么样（设置页那一行，开关开着时才调）：没读过、文件变了当场读
  static func status(of browser: Browsers.Browser, root: URL? = nil) -> Browsers.Status {
    if browser.format == .firefox {
      return BrowserHistory.shared.status(.init(browser: browser, kind: .firefoxBookmarks))
    }
    let root = root ?? Browsers.root(of: browser)
    let source = source(of: browser, root: root)
    if let known = source.known { return .read(known.count) }
    guard !source.files.isEmpty else { return Browsers.missing(browser, in: root) }
    let loaded = load(source.files, isSafari: browser.format == .safari)
    if let failure = loaded.failure { return failure }
    parsed[browser.id] = (source.signature, loaded.bookmarks)
    return .read(loaded.bookmarks.count)
  }

  /// 读几个书签文件、解析、同一家里网址去重。有一个读成了就算读到（一个配置坏了不连累别的）；一个都没读成的带上原因、
  /// 不缓存：没授权时修改时间照样拿得到，按它缓存的话授权前后签名一样，会一直用没读到的旧结果
  private nonisolated static func load(_ files: [URL], isSafari: Bool)
    -> (bookmarks: [Bookmark], failure: Browsers.Status?)
  {
    var datas: [Data] = []
    var failure = Browsers.Status.unreadable
    for file in files {
      do {
        datas.append(try Data(contentsOf: file))
      } catch {
        failure = Browsers.failure(error) ?? failure
      }
    }
    guard !datas.isEmpty else { return ([], failure) }
    var seen = Set<String>()
    let bookmarks = datas.flatMap { isSafari ? parseSafari($0) : parse($0) }
      .filter { seen.insert($0.url).inserted }
    return (bookmarks, nil)
  }

  /// 去掉协议和参数的网址（参与匹配）：https://a.com/b?c → a.com/b。不用 Swift Regex：本机 3000 条浏览历史
  /// 用正则替换两次要约 145 ms
  nonisolated static func bare(_ url: String) -> String {
    var text = Substring(url)
    if let scheme = ["https://", "http://"].first(where: { text.hasPrefix($0) }) {
      text = text.dropFirst(scheme.count)
    }
    if let end = text.firstIndex(where: { $0 == "?" || $0 == "#" }) { text = text[..<end] }
    return String(text)
  }

  private nonisolated static func isWeb(_ url: String) -> Bool {
    url.hasPrefix("http://") || url.hasPrefix("https://")
  }

  /// Chromium 系的 Bookmarks JSON → (标题, 网址)。只收书签栏 / 其他书签 / 移动设备书签下的 http(s) 链接。纯函数，配单测
  /// ponytail: Chrome 同时还写了加密版（EncryptedAccountBookmarks2 等），哪天不再写明文就读不到了；
  /// 解密要钥匙串里的「Chrome Safe Storage」（得用户授权），真到那天再做
  nonisolated static func parse(_ data: Data) -> [Bookmark] {
    guard let json = try? JSONSerialization.jsonObject(with: data) as? [String: Any],
      let roots = json["roots"] as? [String: Any]
    else { return [] }
    var result: [Bookmark] = []
    func walk(_ node: [String: Any]) {
      if node["type"] as? String == "url", let url = node["url"] as? String, isWeb(url) {
        result.append((node["name"] as? String ?? url, url))
      }
      for child in node["children"] as? [[String: Any]] ?? [] { walk(child) }
    }
    for key in ["bookmark_bar", "other", "synced"] {
      if let root = roots[key] as? [String: Any] { walk(root) }
    }
    return result
  }

  /// Safari 的 Bookmarks.plist → (标题, 网址)：递归 Children，收 WebBookmarkTypeLeaf 的 http(s) 链接（URLString），
  /// 标题在 URIDictionary.title。阅读列表（com.apple.ReadingList 文件夹）里也是这样的叶子，当书签一起收。纯函数，配单测
  nonisolated static func parseSafari(_ data: Data) -> [Bookmark] {
    guard
      let root = try? PropertyListSerialization.propertyList(from: data, format: nil)
        as? [String: Any]
    else { return [] }
    var result: [Bookmark] = []
    func walk(_ node: [String: Any]) {
      if node["WebBookmarkType"] as? String == "WebBookmarkTypeLeaf",
        let url = node["URLString"] as? String, isWeb(url)
      {
        result.append(((node["URIDictionary"] as? [String: Any])?["title"] as? String ?? url, url))
      }
      for child in node["Children"] as? [[String: Any]] ?? [] { walk(child) }
    }
    walk(root)
    return result
  }

  nonisolated static func item(_ bookmark: Bookmark, browser: String) -> LauncherItem {
    // 中文域名不显示百分号编码（同 DirectItems.displayName）
    let host = URL(string: bookmark.url)?.host()?.removingPercentEncoding ?? bookmark.url
    let pinyin = AppCatalog.pinyin(bookmark.title)
    // 网址只拿去掉协议和参数的部分参与匹配
    let bare = Self.bare(bookmark.url)
    return LauncherItem(
      kind: .url, target: bookmark.url, title: bookmark.title.isEmpty ? host : bookmark.title,
      subtitle: String(localized: "书签 · \(browser) · \(host)"),
      names: [bookmark.title, bare, pinyin?.full].compactMap { $0.map(LauncherMatch.fold) },
      initials: [pinyin?.initials].compactMap { $0 }, listed: true)
  }
}
