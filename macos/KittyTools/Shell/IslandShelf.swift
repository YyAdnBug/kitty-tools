// 刘海岛的文件暂存架（2026-12-19，拍板 S1–S3、E3「全部按推荐」，PLAN §10「刘海岛的文件暂存」）：拖着文件靠近刘海，岛长出
// 一格「暂存」、松手放进去；点刘海那一张上多一排暂存的文件——点一下用默认的 App 打开，拖出去是文件本身（拖成了就从架子上
// 拿掉，按住 ⌥ 拖是拷贝、留着），右键打开 / 在访达中显示 / 共享 / 压缩 / 移除；行尾共享全部（系统共享面板，隔空投送在里面）、全部压缩成一个 ZIP
// （2026-12-30，做好的包也放进来）、清空。
// 只记位置、不拷文件（S3）：存的是路径，原文件被删、被挪走就从架子上消失（打开那一张、点开 / 拖 / 共享之前核一下在不在；
// 外接盘推出了的留着、画淡；还没问过文件夹授权时开那一张不碰桌面、文稿、下载里的，免得凭空弹授权框）；
// 存进偏好（Prefs.islandShelfItems：这台 Mac 自己的，不注册默认值、不导出不同步），重启还在，手动清空、拖走才没。
// 归刘海岛插件（Feature.island），设置 › 刘海岛「文件暂存」能关（默认开）。怎么认「拖着文件靠近刘海」、放进来和拖出去在
// Island+Shelf.swift；这里是架子本身（增删、去重、上限、核在不在）和画面（那一张上的那一块、拖着时那一格、一个文件的格子）。

import AppKit
import SwiftUI
import UniformTypeIdentifiers

/// 架子：新放的在前。真的岛由 AppDelegate 换成存进偏好的那一份；单测、截图自检、摆出来的岛只在内存里
@Observable final class IslandShelf {
  private(set) var items: [URL]
  @ObservationIgnored private let defaults: UserDefaults?
  /// 外接盘、网络盘里的，放进来时那块盘的 UUID（两块盘都叫「NO NAME」时认得出不是同一块，对标排查 plugins-A5）。没有 UUID 的
  /// 盘（网络盘、序列号是 0 的 FAT32）、以前放进来的不在里面。拿掉的留到退出：撤销清空要放回去
  @ObservationIgnored private var volumes: [String: String] = [:]
  /// 文件图标（访达的那一个；文件不在了按扩展名取）：架子上的东西不多，取过的留着，拿掉时一起丢
  @ObservationIgnored private var icons: [String: NSImage] = [:]

  /// 只在内存里的架子
  init(items: [URL] = []) {
    self.items = items
    defaults = nil
  }

  /// 存在偏好里的架子：读出来时不核在不在（打开那一张时才核：单测宿主里也会建一座真的岛，别让它改 Dev 版的偏好）
  init(defaults: UserDefaults) {
    self.defaults = defaults
    items = (defaults.stringArray(forKey: Prefs.islandShelfItems) ?? []).map { URL(filePath: $0) }
    volumes = defaults.dictionary(forKey: Prefs.islandShelfVolumes) as? [String: String] ?? [:]
  }

  // ponytail: 最多 30 个，再放挤掉最旧的；那一排一次露 5 个，多的横着滚。真要放成百上千个得换成能翻页、能搜的列表
  static let limit = 30

  /// 放进来：这一批排最前（照拖进来的先后），同一个文件只留一份、挪到最前，超过上限挤掉最旧的。返回新加了几个
  @discardableResult func add(
    _ urls: [URL], uuid: (String) -> String? = { IslandShelf.mounted($0) ?? nil }
  ) -> Int {
    let before = Set(items.map(Self.key))
    let merged = Self.adding(urls.map(Self.key), to: items.map(Self.key), limit: Self.limit)
    for path in urls.map(Self.key) { volumes[path] = Self.volume(of: path).flatMap(uuid) }
    set(merged.map { URL(filePath: $0) })
    saveVolumes()
    return merged.filter { !before.contains($0) }.count
  }

  func remove(_ url: URL) {
    let key = Self.key(url)
    set(items.filter { Self.key($0) != key })
  }

  func clear() { set([]) }

  /// 撤销清空：清掉的那些放回去，清空之后新放进来的照旧排在前面
  func restore(_ previous: [URL]) {
    set(
      Self.adding(items.map(Self.key), to: previous.map(Self.key), limit: Self.limit).map {
        URL(filePath: $0)
      })
  }

  /// 去掉已经不在原处的（被删、被挪走、扔进了废纸篓），返回留着的（包括暂时用不了的：所在的盘没接上）。
  /// checksProtected = false：桌面、文稿、下载、iCloud 云盘里的不碰（还没问过文件夹授权时开那一张：一碰系统就弹授权框；
  /// 点开、拖出、共享时才核）
  // ponytail: 在主线程上逐个看文件在不在（本机盘上一个几微秒）；架子上有卡住的网络盘上的文件时这一下会跟着卡。
  // 真碰到再把核对挪到主线程外（要先在 mac-native §3 的 @concurrent 名单里加一类）
  @discardableResult func prune(
    checksProtected: Bool = true, exists: (URL) -> Bool = IslandShelf.exists,
    mounted: (String, String?) -> Bool = IslandShelf.isMounted, home: String = NSHomeDirectory()
  ) -> [URL] {
    let kept = items.filter { url in
      let path = Self.key(url)
      if let volume = Self.volume(of: path), !mounted(volume, volumes[path]) { return true }
      if !checksProtected, Self.isProtected(path, home: home) { return true }
      return exists(url)
    }
    if kept.count != items.count {
      // 日志可记：只有个数
      Log.island.info("暂存：核对时拿掉 \(items.count - kept.count) 个（原文件不在了），还有 \(kept.count) 个")
      set(kept)
    }
    return kept
  }

  /// 现在用得了：所在的盘接着（外接盘、网络盘推出了是暂时用不了，画淡、留着）
  func isAvailable(_ url: URL) -> Bool {
    let path = Self.key(url)
    return Self.volume(of: path).map { Self.isMounted($0, volumes[path]) } ?? true
  }

  /// 文件还在不在原处：只有系统明说「没有这个文件」才算不在。桌面、文稿、下载这些受保护的文件夹没给授权时看不了，
  /// 读不出来的照旧留着（不然一次授权框没点允许，架子上的东西就无声没了）
  nonisolated static func exists(_ url: URL) -> Bool {
    do {
      _ = try FileManager.default.attributesOfItem(atPath: key(url))
      return true
    } catch let error as CocoaError {
      return error.code != .fileReadNoSuchFile && error.code != .fileNoSuchFile
    } catch {
      return true
    }
  }

  /// 外接盘、网络盘接着没有，是不是放进来时的那一块（uuid 是 nil：没记下，只看有没有盘挂在那儿）。插着的是另一块同名的盘、
  /// 没正常推出留下一个空文件夹，都算没接上
  nonisolated static func isMounted(_ volume: String, _ uuid: String?) -> Bool {
    guard let current = mounted(volume) else { return false }
    return uuid == nil || uuid == current
  }

  /// 挂在 volume 上的那块盘的 UUID（盘没有 UUID 是 .some(nil)；没有盘挂在那儿是 nil——空文件夹属于它外面的那块盘）。
  /// /Volumes 下启动盘的那个是符号链接
  nonisolated static func mounted(_ volume: String) -> String?? {
    let point = URL(filePath: volume, directoryHint: .isDirectory).resolvingSymlinksInPath()
    guard let values = try? point.resourceValues(forKeys: [.volumeURLKey, .volumeUUIDStringKey]),
      let root = values.volume, key(root) == key(point)
    else { return nil }
    return .some(values.volumeUUIDString)
  }

  /// 文件在哪块外接盘 / 网络盘上（纯函数）：/Volumes/<名>/… 给 /Volumes/<名>，别处是 nil
  nonisolated static func volume(of path: String) -> String? {
    let parts = path.split(separator: "/", omittingEmptySubsequences: true)
    guard parts.count >= 3, parts[0] == "Volumes" else { return nil }
    return "/Volumes/\(parts[1])"
  }

  /// 受保护的文件夹（桌面、文稿、下载、iCloud 云盘，同 Permissions.protectedFolders）里的（纯函数）：没问过文件夹授权时
  /// 一碰就弹授权框
  nonisolated static func isProtected(_ path: String, home: String) -> Bool {
    ["Desktop", "Documents", "Downloads", "Library/Mobile Documents/com~apple~CloudDocs"].contains {
      path.hasPrefix(home + "/" + $0 + "/")
    }
  }

  /// 临时目录里的（纯函数）：拖进来的是别的程序（包括本 App 的晾衣绳、截图缩略图）临时给的一次性副本，放进架子过一会儿就
  /// 自己没了，不收。temporary 是临时目录（NSTemporaryDirectory，/var 和 /private/var 两种写法都认）
  nonisolated static func isTemporary(_ path: String, temporary: String) -> Bool {
    let root = temporary.hasSuffix("/") ? temporary : temporary + "/"
    let other =
      root.hasPrefix("/private/") ? String(root.dropFirst("/private".count)) : "/private" + root
    return path.hasPrefix(root) || path.hasPrefix(other)
  }

  /// 访达里的图标；文件不在了（摆出来的岛、刚被挪走）、所在的盘没接上、在受保护的文件夹里又还没问过授权（取图标要读文件，
  /// 会弹授权框）时按扩展名取
  func icon(for url: URL) -> NSImage {
    let key = Self.key(url)
    if let icon = icons[key] { return icon }
    let untouchable =
      !isAvailable(url)
      || (!UserDefaults.standard.bool(forKey: Prefs.folderAccessRequested)
        && Self.isProtected(key, home: NSHomeDirectory()))
    let icon =
      !untouchable && Self.exists(url)
      ? NSWorkspace.shared.icon(forFile: key)
      : NSWorkspace.shared.icon(
        for: url.hasDirectoryPath ? .folder : UTType(filenameExtension: url.pathExtension) ?? .data)
    // 碰不得的不留：盘接上、问过授权之后再取真的
    if !untouchable { icons[key] = icon }
    return icon
  }

  private func set(_ next: [URL]) {
    guard next != items else { return }
    items = next
    let kept = Set(next.map(Self.key))
    icons = icons.filter { kept.contains($0.key) }
    guard let defaults else { return }
    if next.isEmpty {
      defaults.removeObject(forKey: Prefs.islandShelfItems)
    } else {
      defaults.set(next.map(Self.key), forKey: Prefs.islandShelfItems)
    }
    saveVolumes()
  }

  /// 只存还在架子上的
  private func saveVolumes() {
    guard let defaults else { return }
    let kept = Set(items.map(Self.key))
    let known = volumes.filter { kept.contains($0.key) }
    if known.isEmpty {
      defaults.removeObject(forKey: Prefs.islandShelfVolumes)
    } else {
      defaults.set(known, forKey: Prefs.islandShelfVolumes)
    }
  }

  /// 认文件用的路径：标准化（去掉 . 和 ..）、不带末尾的斜杠（文件夹从不同地方拖进来，有的带有的不带）
  nonisolated static func key(_ url: URL) -> String {
    let path = url.standardizedFileURL.path(percentEncoded: false)
    return path.count > 1 && path.hasSuffix("/") ? String(path.dropLast()) : path
  }

  /// 放进来之后的架子（纯函数）：新的一批排最前、照原来的先后，已经在架子上的挪到最前，同一个只留一份，最多 limit 个
  static func adding(_ new: [String], to items: [String], limit: Int) -> [String] {
    var seen = Set<String>()
    return Array((new + items).filter { seen.insert($0).inserted }.prefix(limit))
  }

  /// 指针算不算「靠近刘海」（纯函数）：刘海那一块往两边各放宽 nearMargin.width、往下放宽 nearMargin.height
  /// （往上就是屏幕顶边，指针出不去）
  static func isNear(_ point: CGPoint, zone: CGRect) -> Bool {
    let near = CGRect(
      x: zone.minX - nearMargin.width, y: zone.minY - nearMargin.height,
      width: zone.width + nearMargin.width * 2, height: zone.height + nearMargin.height)
    return NSMouseInRect(point, near, false)
  }

  /// 刘海附近放宽多少（拖着文件进了这一圈才长出那一格）：比鼓起那一圈大一点好瞄，又别大到拖进窗口顶上的工具栏也算
  static let nearMargin = CGSize(width: 32, height: 24)

  /// 没有刘海（也没画刘海）的屏上「刘海」在哪（纯函数）：菜单栏正中一块 zoneWidth 宽、菜单栏那么高的地方（拖到这里，
  /// 岛在菜单栏下方照无刘海的样子长出那一格）。菜单栏藏着（全屏、自动隐藏）、是系统自己的灵动岛时没有
  static func capsuleZone(screen: CGRect, menuBar: CGFloat, systemIsland: Bool)
    -> CGRect?
  {
    guard !systemIsland, menuBar >= Island.drawnMinMenuBar else { return nil }
    return CGRect(
      x: screen.midX - zoneWidth / 2, y: screen.maxY - menuBar, width: zoneWidth, height: menuBar)
  }

  static let zoneWidth: CGFloat = 200

  /// 拖出去之后还留不留在架子上（纯函数）：没放成留着；按住 ⌥ 放下（拷贝）留着；别的（挪走、拷进别的 App）拿掉
  static func keeps(after operation: NSDragOperation, option: Bool) -> Bool {
    operation.isEmpty || option
  }
}

/// 那一张上暂存的那一块：拖着文件时是一格「松手放进暂存」，空着是一句怎么用，有文件是一排格子 + 共享全部、清空
struct IslandShelfBlock: View {
  let island: Island
  @Environment(\.accessibilityReduceMotion) private var reduceMotion

  var body: some View {
    let items = island.shelf.items
    Group {
      if island.shelfReceiving {
        target(count: items.count)
      } else if items.isEmpty {
        hint
      } else {
        row(items)
      }
    }
    .animation(Style.Motion.settle.animation(), value: island.shelfReceiving)
  }

  /// 拖着文件时那一格：虚线框，拖到岛上时亮成强调色（现在该松手的地方）
  private func target(count: Int) -> some View {
    let lit = island.shelfTargeted
    let shape = RoundedRectangle(cornerRadius: Style.Radius.card, style: .continuous)
    return HStack(spacing: 10) {
      Image(systemName: "tray.and.arrow.down.fill")
        .font(.system(size: 18, weight: .medium))
        .foregroundStyle(lit ? Style.brand : .white.opacity(0.85))
        .symbolEffect(.bounce, value: lit)
      VStack(alignment: .leading, spacing: 1) {
        Text("松手放进暂存")
          .font(.system(size: 13, weight: .semibold))
          .foregroundStyle(.white.opacity(0.92))
        if count > 0 {
          Text("已有 \(count) 个")
            .font(.system(size: 11).monospacedDigit())
            .foregroundStyle(.white.opacity(0.5))
        }
      }
    }
    .frame(maxWidth: .infinity)
    .frame(height: 60)
    .background(shape.fill(lit ? Style.brand.opacity(0.14) : .white.opacity(0.06)))
    .overlay(
      shape.strokeBorder(
        lit ? Style.brand : .white.opacity(0.28), style: StrokeStyle(lineWidth: 1.5, dash: [5, 4]))
    )
    .animation(Style.Curve.hover, value: lit)
    .accessibilityElement(children: .combine)
  }

  /// 空着：一句怎么放进来——家是刘海（硬件的、画出来的）时拖到刘海上，没有家时拖到主显示器菜单栏正中，那里也接不了
  /// （菜单栏藏着、是系统的灵动岛）时只能拖到开着的这一张上
  private var hint: some View {
    HStack(spacing: 6) {
      Image(systemName: "tray")
      switch island.shelfSpot {
      case .notch: Text("把文件拖到刘海上暂存")
      case .menuBar: Text("把文件拖到菜单栏正中暂存")
      case .here: Text("把文件拖到这里暂存")
      }
    }
    .font(.system(size: 12))
    .foregroundStyle(.white.opacity(0.45))
    .frame(maxWidth: .infinity)
    .padding(.vertical, 12)
    .accessibilityElement(children: .combine)
  }

  /// 有文件：一排格子（放不下横着滚）+ 行尾共享全部、压缩、清空
  private func row(_ items: [URL]) -> some View {
    HStack(spacing: 8) {
      ScrollView(.horizontal, showsIndicators: false) {
        HStack(spacing: 4) {
          ForEach(items, id: \.self) { url in
            IslandShelfTile(url: url, island: island)
              .transition(
                reduceMotion ? .opacity : .scale(scale: 0.9).combined(with: .opacity))
          }
        }
      }
      .frame(height: IslandShelfTile.height)
      .animation(Style.Motion.settle.animation(), value: items)
      HStack(spacing: 6) {
        button("square.and.arrow.up", label: "共享全部") { island.shareShelf() }
        button("doc.zipper", label: "全部压缩成一个 ZIP") { island.compressShelf() }
        // 只是从架子上拿掉、文件不动，能撤销：不算危险（mac-whisker §3），中性色
        button("xmark", label: "清空暂存") { island.clearShelf() }
      }
    }
    .padding(.vertical, 6)
  }

  private func button(
    _ symbol: String, label: LocalizedStringResource, run: @escaping () -> Void
  ) -> some View {
    Button(action: run) {
      Image(systemName: symbol)
        .font(.system(size: 12, weight: .semibold))
        .foregroundStyle(.white.opacity(0.85))
        .frame(width: 26, height: 26)
        .background(Circle().fill(.white.opacity(0.12)))
        .contentShape(Circle())
    }
    .buttonStyle(IslandButtonStyle())
    .help(Text(label))
    .accessibilityLabel(Text(label))
  }
}

/// 架子上的一个文件：32 pt 图标 + 10 pt 文件名（中间截断），宽 56。鼠标交给盖在上面的 ShelfGrip（点开、拖走、右键）
struct IslandShelfTile: View {
  let url: URL
  let island: Island
  static let width: CGFloat = 56
  static let height: CGFloat = 52

  var body: some View {
    let name = url.lastPathComponent
    let icon = island.shelf.icon(for: url)
    VStack(spacing: 4) {
      Image(nsImage: icon)
        .resizable()
        .frame(width: 32, height: 32)
      Text(verbatim: name)
        .font(.system(size: 10))
        .foregroundStyle(.white.opacity(0.75))
        .lineLimit(1)
        .truncationMode(.middle)
    }
    .frame(width: Self.width, height: Self.height)
    // 所在的盘没接上：暂时用不了，画淡、留着
    .opacity(island.shelf.isAvailable(url) ? 1 : 0.4)
    .overlay { ShelfGrip(url: url, icon: icon, island: island) }
    .accessibilityElement(children: .ignore)
    .accessibilityLabel(Text(verbatim: name))
    .accessibilityAddTraits(.isButton)
    .accessibilityAction { island.openShelfItem(url) }
    .accessibilityAction(named: Text("在访达中显示")) { island.revealShelfItem(url) }
    .accessibilityAction(named: Text("共享…")) { island.shareShelf([url]) }
    .accessibilityAction(named: Text("压缩")) { island.compressShelf([url]) }
    .accessibilityAction(named: Text("移除")) { island.removeFromShelf(url) }
  }
}

/// 一个格子的鼠标（SwiftUI 的格子在这块真视图下面）：点一下打开、拖过 3 点开始拖（拖的是文件本身）、右键 / ⌃ 点按菜单。
/// SwiftUI 的 onDrag 不告诉拖完放成了没有，拖成了要从架子上拿掉，所以拖放会话自己起（同晾衣绳的卡片）
private struct ShelfGrip: NSViewRepresentable {
  let url: URL
  let icon: NSImage
  let island: Island

  func makeNSView(context: Context) -> Grip { Grip() }

  func updateNSView(_ view: Grip, context: Context) {
    view.url = url
    view.icon = icon
    view.island = island
  }

  final class Grip: NSView, NSDraggingSource {
    var url: URL?
    var icon: NSImage?
    weak var island: Island?
    /// 按下的位置（拖过 3 点才开始拖）
    private var pressedAt: NSPoint?

    override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }
    override func isAccessibilityElement() -> Bool { false }

    override func mouseDown(with event: NSEvent) {
      if event.modifierFlags.contains(.control) { return popUp(event) }
      // 双击的第二下：第一下已经打开了，吞掉（不再打开一次）
      guard event.clickCount < 2 else { return }
      pressedAt = convert(event.locationInWindow, from: nil)
    }

    override func mouseDragged(with event: NSEvent) {
      guard let pressedAt, let url else { return }
      let point = convert(event.locationInWindow, from: nil)
      guard abs(point.x - pressedAt.x) > 3 || abs(point.y - pressedAt.y) > 3 else { return }
      self.pressedAt = nil
      guard island?.shelfDragBegan(url) == true else { return }
      let item = NSDraggingItem(pasteboardWriter: url as NSURL)
      item.setDraggingFrame(
        CGRect(x: bounds.midX - 16, y: bounds.maxY - 32, width: 32, height: 32), contents: icon)
      beginDraggingSession(with: [item], event: event, source: self)
    }

    override func mouseUp(with event: NSEvent) {
      guard pressedAt != nil, let url else { return }
      pressedAt = nil
      island?.openShelfItem(url)
    }

    override func rightMouseDown(with event: NSEvent) { popUp(event) }

    /// 右键菜单：弹着的时候岛不按指针算进出（指针在菜单上，不然卡片 1.5 秒后自己收了）
    private func popUp(_ event: NSEvent) {
      guard let url, let island else { return }
      island.holdPointer(true)
      NSMenu.popUpContextMenu(island.shelfMenu(for: url), with: event, for: self)
      island.holdPointer(false)
    }

    /// 拖出去的是文件本身：访达照它自己的规矩挪 / 拷（同一块盘上挪、按住 ⌥ 拷，别的盘拷），别的 App 拷；本 App 里只拷
    func draggingSession(
      _ session: NSDraggingSession, sourceOperationMaskFor context: NSDraggingContext
    ) -> NSDragOperation {
      context == .withinApplication ? .copy : [.copy, .move, .generic]
    }

    func draggingSession(
      _ session: NSDraggingSession, endedAt screenPoint: NSPoint, operation: NSDragOperation
    ) {
      guard let url else { return }
      island?.shelfDragEnded(
        url, operation: operation, option: NSEvent.modifierFlags.contains(.option))
    }
  }
}
