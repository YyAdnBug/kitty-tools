// 启动台的 App 目录（SPEC §5.3）：复用启动器的 AppCatalog.scan()（同一份目录、同一套去重和中文名、拼音、首字母），
// 只留 .app——不要系统设置的面板，也不要访达和 CoreServices/Applications 里的（macOS 15 的启动台里都没有，
// shows）。扫的时候顺带取 bundle id、是不是从 App Store 装的（Contents/_MASReceipt/receipt，而且不在 /System 下）、
// LSApplicationCategoryType（文件夹名字用），都只读 Info.plist / 看文件在不在，便宜。显示名、搜索用的名字直接沿用 LauncherItem，和现有启动器一致。
// 图标在后台画成位图、常驻在 LaunchpadIcons（2026-10-18 真机反馈后；原来是面板收起后闲下来放掉），按 App 包的修改时间认：
// 升级换了图标的重画，卸掉的放掉（第三轮体检 B3）。

import AppKit

nonisolated struct LaunchpadProjectApp: Identifiable, Sendable {
  let id: String
  let ref: LaunchpadAppRef
  let item: LauncherItem
  let url: URL
  let isSystem: Bool
  let inUtilities: Bool
  let isAppStore: Bool
  /// LSApplicationCategoryType 的本地化名（「效率」「工具」…）；没有 / 不认识的是 nil
  let category: String?
  /// App 包的修改时间（包本身和 Contents/Info.plist 取晚的）：升级、换了自定义图标都会变，图标位图按它认（B3）
  var modified: Date? = nil

  var path: String { ref.path }
  var bundleID: String? { ref.bundleID }
  var name: String { item.title }
}

enum LaunchpadCatalog {
  /// 扫本机的 .app。排序按显示名的本地化顺序，新装的 App 追加到布局末尾时顺序稳定。
  /// 后台扫（F31）：`@concurrent` 让它离开主 actor 跑；用到的 AppCatalog / LauncherItem 都是
  /// nonisolated + Sendable，回来仍是 Sendable 的数组
  @concurrent
  nonisolated static func loadInBackground() async -> [LaunchpadProjectApp] { load() }

  nonisolated static func load() -> [LaunchpadProjectApp] {
    let scanned = AppCatalog.scan().filter(shows).map { app($0) }
      .sorted { $0.name.localizedStandardCompare($1.name) == .orderedAscending }
    return disambiguated(scanned)
  }

  /// 启动台列不列这一项：只要 .app，/System/Library/CoreServices 下的不要——访达、CoreServices/Applications 里的
  /// 钥匙串访问、归档实用工具这些（启动器扫了它们，第四轮体检 E9；系统的启动台也不列）；连 Info.plist 都没有的
  /// 「.app」文件夹也不要（装命令行工具带进来的，点了没反应；系统的启动台同样不列，启动器里照样搜得到）
  nonisolated static func shows(_ item: LauncherItem) -> Bool {
    item.kind == .app && !item.target.hasPrefix("/System/Library/CoreServices/")
      && !isBareFolder(item.target)
  }

  /// 名字叫 .app、里面没有 Info.plist 的文件夹（iPhone / iPad App 的在里面那层包里，算有）
  nonisolated static func isBareFolder(_ path: String) -> Bool {
    var isDirectory: ObjCBool = false
    return FileManager.default.fileExists(atPath: path, isDirectory: &isDirectory)
      && isDirectory.boolValue
      && !FileManager.default.fileExists(atPath: path + "/Contents/Info.plist")
      && AppCatalog.wrappedBundle(URL(filePath: path)) == nil
  }

  /// 同一个 bundle id 有两份时（Xcode / Xcode-beta…）只留一格会丢一个 App：后面几份按路径认（F26）。
  /// 路径在布局里照样能打开；导入旧库时这些份退回按标题对。纯函数，单测直接喂假 App。
  nonisolated static func disambiguated(_ apps: [LaunchpadProjectApp]) -> [LaunchpadProjectApp] {
    var seen = Set<String>()
    return apps.map { app in
      guard seen.insert(app.id).inserted else {
        return LaunchpadProjectApp(
          id: app.path, ref: LaunchpadAppRef(bundleID: nil, path: app.path), item: app.item,
          url: app.url, isSystem: app.isSystem, inUtilities: app.inUtilities,
          isAppStore: app.isAppStore, category: app.category, modified: app.modified)
      }
      return app
    }
  }

  /// 一个 .app 的额外信息（bundle id、分类、收据）；读不到 bundle id 时按路径认
  nonisolated static func app(_ item: LauncherItem) -> LaunchpadProjectApp {
    let url = URL(filePath: item.target)
    let info = infoPlist(url)
    let bundleID = info?["CFBundleIdentifier"] as? String ?? Bundle(url: url)?.bundleIdentifier
    let path = item.target
    let categoryKey = info?["LSApplicationCategoryType"] as? String
    // Safari 之类 /Applications 里指向 /System/Cryptexes 的符号链接：按解开链接后的路径算「系统 App」（F43）
    let resolved = url.resolvingSymlinksInPath().path
    return LaunchpadProjectApp(
      id: bundleID ?? path,
      ref: LaunchpadAppRef(bundleID: bundleID, path: path),
      item: item, url: url,
      isSystem: resolved.hasPrefix("/System/"),
      inUtilities: resolved.hasPrefix("/System/Applications/Utilities/"),
      isAppStore: !path.hasPrefix("/System/")
        && FileManager.default.fileExists(atPath: path + "/Contents/_MASReceipt/receipt"),
      category: categoryKey.flatMap(categoryName),
      modified: modificationDate(resolved))
  }

  /// 包本身和 Contents/Info.plist 的修改时间取晚的：整个换掉的包、只改了包里文件的升级（Info.plist 的版本号总会变）、
  /// 在访达里换了自定义图标（包里多一个 Icon 文件）都认得出。按解开链接后的路径取（/Applications/Safari.app 是链接）
  nonisolated static func modificationDate(_ path: String) -> Date? {
    [path, path + "/Contents/Info.plist"]
      .compactMap {
        (try? FileManager.default.attributesOfItem(atPath: $0))?[.modificationDate] as? Date
      }
      .max()
  }

  /// 建文件夹时的名字：两个 App 分类相同时用它，不同就用第一个的；第一个没分类就用第二个的（G12），
  /// 都没有叫「未命名」（SPEC R4）
  nonisolated static func folderName(first: LaunchpadProjectApp?, second: LaunchpadProjectApp?)
    -> String
  {
    let shared = first?.category == second?.category ? first?.category : nil
    return shared ?? first?.category ?? second?.category ?? LaunchpadLayout.untitledFolder
  }

  /// 这些 App 里有没有 App Store 装的（抖动模式只有它们显示 ✕）
  nonisolated static func canDelete(_ app: LaunchpadProjectApp) -> Bool { app.isAppStore }

  /// 包里的 Info.plist（解析失败返回 nil；只用来取 bundle id、分类）
  private nonisolated static func infoPlist(_ url: URL) -> [String: Any]? {
    guard let data = try? Data(contentsOf: url.appending(path: "Contents/Info.plist")) else {
      return nil
    }
    return try? PropertyListSerialization.propertyList(from: data, format: nil) as? [String: Any]
  }

  /// LSApplicationCategoryType → 分类名（文件夹名字）。系统自带的分类都在这里；第三方自定义的不认识就是 nil。
  /// 用系统设置里那套叫法（工具、效率、图形与设计…）。建文件夹那一刻的界面语言（拍板 D6：建出来就是用户的名字，
  /// 换语言不改；认文件夹靠编号，不靠名字）
  nonisolated static func categoryName(_ key: String) -> String? {
    let tail = key.hasPrefix("public.app-category.") ? String(key.dropFirst(20)) : key
    return category(tail).map { String(localized: $0) }
  }

  /// 分类的叫法（函数直接 return switch：字典字面量、元组里的字不保证都抽得进目录）
  nonisolated private static func category(_ tail: String) -> LocalizedStringResource? {
    switch tail {
    case "business": "商务"
    case "developer-tools": "开发者工具"
    case "education": "教育"
    case "entertainment": "娱乐"
    case "finance": "财务"
    // 游戏的子分类都并进「游戏」（F43；LSApplicationCategoryType 里它们是单独的值）
    case "games", "action-games", "adventure-games", "arcade-games", "board-games", "card-games",
      "casino-games", "dice-games", "educational-games", "family-games", "kids-games",
      "music-games",
      "puzzle-games", "racing-games", "role-playing-games", "simulation-games", "sports-games",
      "strategy-games", "trivia-games", "word-games":
      "游戏"
    case "graphics-design": "图形与设计"
    case "healthcare-fitness": "健康与健身"
    case "lifestyle": "生活"
    case "medical": "医疗"
    case "music": "音乐"
    case "news": "新闻"
    case "photography": "摄影"
    case "productivity": "效率"
    case "reference": "参考"
    case "social-networking": "社交"
    case "sports": "体育"
    case "travel": "旅行"
    case "utilities": "工具"
    case "video": "视频"
    case "weather": "天气"
    case "books": "图书"
    case "food-and-drink": "美食佳饮"
    case "magazines-newspapers": "杂志与报纸"
    case "shopping": "购物"
    default: nil
    }
  }
}

/// 图标位图缓存（2026-10-18 真机反馈「第一次打开卡一阵」）：每个 App 的图标在**后台**按显示尺寸画成一张位图，
/// **常驻**（本机 111 个、185 px 见方约 15 MB；用户定的，不再闲两分钟就放掉），打开时只贴位图。
/// 原来交给界面的是系统的多尺寸 NSImage，每画一次都按尺寸重新渲染：本机 111 个第一次画 1.8 s、之后每遍 0.25 s，全在主线程。
/// 还没画好的先给一块透明占位，画好一批 `generation` 加一、界面自己刷新（@Observable）。`synchronous`（单测、截图自检）：缺了当场画。
/// 位图按 App 包的修改时间认（第三轮体检 B3）：升级换了图标的照新的重画（画好之前旧图照样显示），卸掉的扫完目录时放掉（`prune`）。
/// `NSWorkspace.icon(forFile:)` 文档写明任何线程都能调；画位图用这一个线程自己的 NSGraphicsContext。
@Observable
@MainActor
final class LaunchpadIcons {
  /// 位图本身不进观察（同步模式在界面求值时就地写，写观察中的属性会让 SwiftUI 报「更新中改状态」）
  @ObservationIgnored private var bitmaps: [String: (image: NSImage, modified: Date?)] = [:]
  /// 后台画好一批就加一：界面读它，画好了自己刷新
  private var generation = 0
  @ObservationIgnored private var rendering: Set<String> = []
  /// discardAll 一次加一：放掉之前就在后台画的那批晚到了不收
  @ObservationIgnored private var epoch = 0
  /// 位图的边长（像素）：按最大那块屏上的图标 × 缩放倍数取，屏变大了重画
  @ObservationIgnored private(set) var pixelSize: Int
  @ObservationIgnored let synchronous: Bool

  init(synchronous: Bool = true, pixelSize: Int = 164) {
    self.synchronous = synchronous
    self.pixelSize = pixelSize
  }

  func icon(for app: LaunchpadProjectApp, size: CGFloat) -> NSImage {
    _ = generation
    if let cached = bitmaps[app.id], cached.modified == app.modified { return cached.image }
    if synchronous {
      let image =
        Self.render(path: app.path, pixelSize: pixelSize).map(Self.image) ?? Self.placeholder
      bitmaps[app.id] = (image, app.modified)
      return image
    }
    prewarm([app])
    // 升级换了图标的：新的画好之前旧图照样显示，不闪成空白
    return bitmaps[app.id]?.image ?? Self.placeholder
  }

  /// 后台把还没画的画好（App 启动、目录扫完时调；界面要了一个没画的也会走到这里）；`pixelSize` 变大了全部重画
  func prewarm(_ apps: [LaunchpadProjectApp], pixelSize wanted: Int? = nil) {
    if let wanted, wanted > pixelSize {
      pixelSize = wanted
      // 旧的先留着显示，新的一张张换上（尺寸不对的晚到结果在 start 里丢掉）
      rendering.removeAll()
      start(apps)
      return
    }
    // 没画过的、App 包改过的（升级换了图标，B3）
    start(
      apps.filter { app in
        !rendering.contains(app.id) && bitmaps[app.id].map { $0.modified != app.modified } ?? true
      })
  }

  /// 目录扫完：已经不在目录里的（卸掉了）放掉
  func prune(keeping apps: [LaunchpadProjectApp]) {
    let ids = Set(apps.map(\.id))
    bitmaps = bitmaps.filter { ids.contains($0.key) }
  }

  private func start(_ apps: [LaunchpadProjectApp]) {
    guard !apps.isEmpty else { return }
    let items = apps.map { (id: $0.id, path: $0.path) }
    let modified = Dictionary(apps.map { ($0.id, $0.modified) }) { first, _ in first }
    for item in items { rendering.insert(item.id) }
    let (size, epoch) = (pixelSize, epoch)
    Task { [weak self] in
      let results = await Self.renderAll(items, pixelSize: size)
      guard let self, size == self.pixelSize, epoch == self.epoch else { return }
      for item in items { rendering.remove(item.id) }
      for (id, bitmap) in results { bitmaps[id] = (Self.image(bitmap), modified[id] ?? nil) }
      generation += 1
    }
  }

  /// 全部放掉（功能开关关掉启动台时，约 15 MB）；再要时照常后台重画
  func discardAll() {
    bitmaps.removeAll()
    rendering.removeAll()
    epoch += 1
  }

  /// 已经画好的有几个（单测用）
  var count: Int { bitmaps.count }

  @concurrent
  nonisolated private static func renderAll(
    _ items: [(id: String, path: String)], pixelSize: Int
  ) async -> [(String, CGImage)] {
    items.compactMap { item in render(path: item.path, pixelSize: pixelSize).map { (item.id, $0) } }
  }

  /// 一个 App 的图标画成 `pixelSize` 见方的位图（任何线程都能调）
  nonisolated static func render(path: String, pixelSize: Int) -> CGImage? {
    let side = max(pixelSize, 1)
    guard
      let context = CGContext(
        data: nil, width: side, height: side, bitsPerComponent: 8, bytesPerRow: 0,
        space: CGColorSpace(name: CGColorSpace.sRGB) ?? CGColorSpaceCreateDeviceRGB(),
        bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)
    else { return nil }
    let icon = NSWorkspace.shared.icon(forFile: path)
    let previous = NSGraphicsContext.current
    NSGraphicsContext.current = NSGraphicsContext(cgContext: context, flipped: false)
    icon.draw(in: NSRect(x: 0, y: 0, width: side, height: side))
    NSGraphicsContext.current = previous
    return context.makeImage()
  }

  /// 位图包成只有这一张的 NSImage（尺寸按 @2x 记，交给 NSImageView / SwiftUI 缩放，不再重渲染）
  private static func image(_ bitmap: CGImage) -> NSImage {
    NSImage(cgImage: bitmap, size: NSSize(width: bitmap.width / 2, height: bitmap.height / 2))
  }

  /// 还没画好时的占位：透明（不画灰方块，免得一开一闪）
  static let placeholder = NSImage(size: NSSize(width: 1, height: 1))
}
