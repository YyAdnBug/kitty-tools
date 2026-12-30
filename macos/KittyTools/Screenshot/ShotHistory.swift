// 截图历史（2026-10-26 拍板，macos/build/research/shot-history-2026-10-26/decisions.html）：截图、长截图、钉过的、
// 录屏、录音、GIF 都进这一个历史（拍板 B1：识字和翻译不产出图，不进）。
// 每条存**原图 + 标注（JSON）+ 一张小缩略图**，拷贝 / 存储 / 钉图要的成品图用时再合成（拍板 A1）——标注和原图分开存
// 才能回头接着改，成品再存一份就是双倍磁盘。**马赛克例外**：它打进存下的原图、不进标注（第四轮体检 E6，bakingMosaics），
// 盘上不留打码底下的明文。录制的只记文件路径和一张封面，不复制那个文件。
// 自己一个库（拍板 A2）：<数据目录>/shots/<id>.png 是原图、<id>-t.png 是缩略图，记录在主库的 shots 表，
// 和剪贴板的图片库各管各的（拷贝出去的截图照旧也进剪贴板历史）。
// 留 30 天、总共最多 2 GB，超了先删最旧的（拍板 A3，Prefs.shotHistoryDays / shotHistoryMegabytes）；
// 「保留截图历史」关掉后不再记、已记的留着（拍板 B3，Prefs.shotHistory）。历史不进全局同步（图太大）。
// 图里的字（第七轮体检 N2，对标那类剪贴板工具搜截图里的字）：截图、长截图记下来以后，闲下来时一条一条在识字子进程里补上
// （readNextText，和剪贴板后台识字同一个 OCR.recognizeTextInHelper），旧的也补；录屏、录音、GIF 不识。存在 shots 表的 ocr_text
// 列（nil = 还没识，"" = 识过、图里没字），历史窗口按它搜、命中时卡片底下露一行摘录。原图换过（马赛克打进原图、裁过）就清掉重识：
// 打码底下的字不能留在库里。
// 写图、编码、读原图、删掉的那几条的原图和缩略图都在 @concurrent 里做，主线程只写库（第三轮体检 R6 B9：原来
// writeFiles / thumbnail 没标 @concurrent，其实在主线程上跑）；拖出去用的临时文件用的时候不删（见 dragFile）。
// **记历史不挡出图**：截图那条路先拷贝 / 存储 / 钉图，这里在后面并行记，拷贝 / 存储编好的那份 PNG 直接拿来当原图
// （历史也按 72 × 倍率的 DPI 编，没画标注时两份一模一样），缩略图用现成的成品图做。

import AppKit
import CoreGraphics
import Foundation
import UniformTypeIdentifiers

/// 历史里一条的那几样操作（AppDelegate 接到截图那条路上：拷贝、快速保存、另存为、钉到屏幕、识字并拷贝、改标注）。
/// 截图历史窗口（ShotHistoryModel）和晾衣绳（Clothesline）共用一份，不各接一遍
@MainActor struct ShotActions {
  var copy: @MainActor (ShotHistory.Item) -> Void = { _ in }
  var save: @MainActor (ShotHistory.Item) -> Void = { _ in }
  var saveAs: @MainActor (ShotHistory.Item) -> Void = { _ in }
  var pin: @MainActor (ShotHistory.Item) -> Void = { _ in }
  var recognize: @MainActor (ShotHistory.Item) -> Void = { _ in }
  var edit: @MainActor (ShotHistory.Item) -> Void = { _ in }
  /// 录屏转成 GIF / 压缩（第四轮体检 U1：原来只有角落的视频卡上有，卡片滑走就找不到了；VideoJob.available 给哪几件）。
  /// onLine：从晾衣绳上的卡点的——做好的那份也挂上绳子（同角落的视频卡做好叠一张新卡，2026-12-20：原来只进历史，
  /// 绳子上什么都没多）；历史窗口里点的只进历史
  var convert: @MainActor (ShotHistory.Item, VideoJob, _ onLine: Bool) -> Void = { _, _, _ in }
  /// 录屏、录音转文字（插件「转文字」第 3 批）：开文字稿窗口
  var transcribe: @MainActor (ShotHistory.Item) -> Void = { _ in }
  /// 多选时一起做（2026-10-27）：拷贝写成几个文件进剪贴板（剪贴板只装得下一张图），存储一次说一句话
  var copyMany: @MainActor ([ShotHistory.Item]) -> Void = { _ in }
  var saveMany: @MainActor ([ShotHistory.Item]) -> Void = { _ in }
  /// 「从历史里删掉」：不问，岛上能撤销（同历史窗口里的删除）
  var forget: @MainActor (ShotHistory.Item) -> Void = { _ in }
  /// 历史窗口里删掉了几条：岛上说一声、给「撤销」
  var deleted: @MainActor (Int) -> Void = { _ in }
  /// 「共享…」（产品体检 C5）：系统的共享面板，给的是拖出去的那一份（录制的给文件本身的克隆）
  var share: @MainActor (ShotHistory.Item) -> Void = { _ in }
  /// 「上传并拷贝链接」（2026-12-19，ShotUpload）：截图才有，传成品图（带标注合成好的那张）
  var upload: @MainActor (ShotHistory.Item) -> Void = { _ in }
  /// 「在历史里看」：打开截图历史窗口
  var openHistory: @MainActor () -> Void = {}
  /// 说一句（接到刘海岛上，第二个参数是警告不警告）：Island.announce 只给读屏，用户看不见
  var notice: @MainActor (String, Bool) -> Void = { _, _ in }
}

@MainActor @Observable final class ShotHistory {
  /// 这一条是什么（录制的三种只记文件）
  enum Kind: String, Codable, CaseIterable, Sendable {
    case shot, scroll, video, audio, gif

    /// 种类的名字（卡片角上、旁白、搜索）：录屏 / 录音是名词，同 ScreenRecorder.Medium.nounResource
    var titleResource: LocalizedStringResource {
      switch self {
      case .shot: "截图"
      case .scroll: "长截图"
      case .video: ScreenRecorder.Medium.screen.nounResource
      case .audio: ScreenRecorder.Medium.audio.nounResource
      case .gif: "GIF"
      }
    }

    var title: String { String(localized: titleResource) }
  }

  struct Item: Identifiable, Equatable, Sendable {
    let id: UUID
    var kind: Kind
    var createdAt: Date
    /// 原图的像素尺寸（录制的是封面的）
    var pixelSize: CGSize
    /// 像素 / 点
    var scale: CGFloat
    /// 截的时候前台是哪个 App
    var source: String?
    /// 存过盘的话存到哪了（文件可能被挪走、删掉，拍板 D2：那一条照常能看能改）
    var savedPath: String?
    /// 录制的那个文件
    var filePath: String?
    /// 当初画的标注（拍板 A1：回头接着改用的）
    var annotations: [Annotation] = []
    /// 钉过的时间（拍板 B2：历史里能再钉出来）
    var pinnedAt: Date?
    /// 当初在屏幕上框的那一块（点，全局坐标）：钉回原来的位置用（拍板 B2）；录制的没有
    var frame: CGRect?
    /// 原图 + 缩略图占多少字节（算总量上限用）
    var bytes: Int = 0
    /// 透明圆角带阴影的窗口截图（第五轮体检 N1）：再钉出来时不套圆角和描边、圆钮放在窗口里；裁过就不算了
    var isWindow = false
    /// 图里认出来的字（第七轮体检 N2）：nil = 还没识（录制的那几条一直是 nil），"" = 识过、图里没字
    var text: String?
  }

  /// 新的在前
  private(set) var items: [Item] = [] {
    didSet {
      positions = Dictionary(
        items.enumerated().map { ($1.id, $0) }, uniquingKeysWith: { first, _ in first })
      revision &+= 1
    }
  }
  /// 按编号找在第几条（晾衣绳每帧要找挂着的那几条，P2：原来每张卡都在整个历史里线性找一遍）
  @ObservationIgnored private var positions: [UUID: Int] = [:]
  /// items 变一次加一（历史窗口按它缓存分组，不用每次比整个数组）
  private(set) var revision = 0
  private let db: Database
  private let directory: URL
  /// 开关和上限读哪儿（单测注入临时域）
  var defaults = UserDefaults.standard

  /// 缩略图最长边（历史窗口的网格用，第 2 批）
  nonisolated static let thumbnailSide = 480

  init(db: Database, directory: URL) throws {
    self.db = db
    self.directory = directory
    try FileManager.default.createDirectory(at: directory, withIntermediateDirectories: true)
    try db.execute(
      """
      CREATE TABLE IF NOT EXISTS shots(
        id TEXT PRIMARY KEY, kind TEXT NOT NULL,
        created_at REAL NOT NULL, -- Date.timeIntervalSinceReferenceDate，读写无精度损失
        pixel_width INTEGER NOT NULL, pixel_height INTEGER NOT NULL, scale REAL NOT NULL,
        source_name TEXT, saved_path TEXT, file_path TEXT,
        annotations TEXT, -- [Annotation] 的 JSON（拍板 A1）
        pinned_at REAL, bytes INTEGER NOT NULL DEFAULT 0,
        frame TEXT, -- 当初框的那一块（NSStringFromRect），钉回原位用
        window INTEGER, -- 1 = 透明圆角带阴影的窗口截图（第五轮体检 N1）
        ocr_text TEXT) -- 图里的字（第七轮体检 N2）：NULL = 还没识
      """)
    // 旧库补列（幂等，每次启动都跑；旧版本读写都写明列名，碰不到新加的列）
    let columns = try db.query("PRAGMA table_info(shots)", row: { $0.text(1) })
    if !columns.contains("frame") {
      try db.execute("ALTER TABLE shots ADD COLUMN frame TEXT")
    }
    if !columns.contains("window") {
      try db.execute("ALTER TABLE shots ADD COLUMN window INTEGER")
    }
    if !columns.contains("ocr_text") {
      try db.execute("ALTER TABLE shots ADD COLUMN ocr_text TEXT")
    }
    try db.execute("CREATE INDEX IF NOT EXISTS shots_created_at ON shots(created_at DESC)")
    try reload()
    prune()  // 关了几天再开：过期的这时就清掉，不等下一次截图
  }

  /// 记不记（功能关着、「保留截图历史」关掉时整个不记）
  var isOn: Bool { Feature.screenshot.isOn && defaults.bool(forKey: Prefs.shotHistory) }

  // MARK: 记一条

  /// 这一条（按编号，O(1)）
  func item(_ id: UUID) -> Item? { positions[id].map { items[$0] } }

  /// 截图 / 长截图：原图和缩略图写盘、入库。返回这一条的 id（没记返回 nil）。
  /// png：拷贝 / 存储时已经编好的原图（R6：同一张图不再编第二遍；nil 就在这里编）；
  /// composed：成品图（原图 + 标注），缩略图照它缩（nil 就在这里合成）。
  /// **马赛克打进存下的原图**（第四轮体检 E6，bakingMosaics）：盘上不留马赛克底下的明文，回头改标注也删不掉它
  @discardableResult func record(
    _ image: CGImage, png: Data? = nil, composed: CGImage? = nil, scale: CGFloat,
    kind: Kind = .shot, annotations: [Annotation] = [], source: String? = nil, saved: URL? = nil,
    pinned: Bool = false, frame: CGRect? = nil, window: Bool = false, id: UUID = UUID()
  ) async -> UUID? {
    guard isOn else { return nil }
    let shown = composed ?? Self.compose(image, annotations: annotations, scale: scale)
    let (stored, kept) = Self.bakingMosaics(image, annotations: annotations, scale: scale)
    guard
      let bytes = await write(
        stored, png: stored === image ? png : nil, thumbnailOf: shown, scale: scale, id: id)
    else { return nil }
    add(
      Item(
        id: id, kind: kind, createdAt: .now,
        pixelSize: CGSize(width: image.width, height: image.height), scale: scale, source: source,
        savedPath: saved?.path, filePath: nil, annotations: kept,
        pinnedAt: pinned ? .now : nil, frame: frame, bytes: bytes, isWindow: window))
    return id
  }

  /// 马赛克打进原图（第四轮体检 E6）：返回要存的原图（原图 + 马赛克）和去掉马赛克的标注；没有马赛克原样返回。
  /// 历史存的是原图 + 标注（拍板 A1），马赛克也算标注的话，盘上就是没打码的明文、改标注时还能把码删掉——
  /// 打进图里以后它就是图的一部分，选不中也删不掉；其余标注照旧能改。马赛克在最底下一层（drawAll 先画它），
  /// 先打进原图再画其余标注，和一起画出来的成品一样。纯函数，配单测
  static func bakingMosaics(_ original: CGImage, annotations: [Annotation], scale: CGFloat) -> (
    image: CGImage, annotations: [Annotation]
  ) {
    let mosaics = annotations.filter { $0.tool == .mosaic }
    guard !mosaics.isEmpty else { return (original, annotations) }
    return (
      compose(original, annotations: mosaics, scale: scale),
      annotations.filter { $0.tool != .mosaic }
    )
  }

  /// 录屏 / 录音 / GIF：文件归快速保存的文件夹管，这里只记路径和一张封面（拍板 B1）。
  /// id 两个 record 都可以先给（晾衣绳 2026-12-09：卡片飞到绳子上那一刻历史可能还没记好，先拿这个编号挂上占位图）
  @discardableResult func record(
    file: URL, poster: CGImage?, kind: Kind, scale: CGFloat = 2, source: String? = nil,
    id: UUID = UUID()
  ) async -> UUID? {
    guard isOn else { return nil }
    let bytes = poster == nil ? 0 : await write(poster!, thumbnailOf: poster!, scale: 1, id: id)
    add(
      Item(
        id: id, kind: kind, createdAt: .now,
        pixelSize: poster.map { CGSize(width: $0.width, height: $0.height) } ?? .zero, scale: scale,
        source: source, savedPath: file.path, filePath: file.path, bytes: bytes ?? 0))
    return id
  }

  /// 改完标注回写（拍板 C4：更新同一条，原图不动）。
  /// **缩略图跟着重做**：它画的是成品（原图 + 标注），不重做的话历史里看着像没改过
  /// （2026-10-26 用户手测报的）。composed 是标注窗口出图时那张成品，缩略图直接照它缩——原来在主线程上读整张原图、
  /// 全分辨率再合成一遍（长截图 3000 × 30000 时内存翻几倍，第三轮体检 R6）。标注没变就什么都不做。
  /// 拖出去的那份旧的不再用（R2：原来照旧拖它，改完标注拖出去的还是旧图）。
  /// 新画的马赛克打进原图、不进标注（第四轮体检 E6，同 record）：original 是标注遮罩里那张没画标注的图（不给就读盘），
  /// 只有画了马赛克时才重渲、重写一遍原图（长截图整张重渲，内存翻倍，只在这时付）。
  /// **先写原图、再改标注**：马赛克先原样留在标注里（内存和库），原图打好码写完盘、而且仍是最后一次改的，才把它从标注里
  /// 拿掉、占用跟着改（同一条 UPDATE）。这中间拷贝 / 钉图 / 拖出去合成的都带着码；中途闪退、写盘失败，码还在标注里——
  /// 最多是盘上的图已经打过码、标注里又叠一层，不会露出明文。
  /// 同一扇遮罩里拷贝过带马赛克的、再删掉马赛克拷贝：标注和上次一样（码已经不在标注里），什么都不做，历史里照样有码——
  /// 往多打码的方向错，留着
  /// cropped（第四轮体检 X17）：original 是裁好的原图、标注已经平移到它的坐标里——这时一定重写原图（马赛克照样打进去），
  /// 写完盘才连同标注、尺寸一起换（同上「先写原图、再改标注」：换之前读到的还是旧原图 + 旧标注，对得上）；当初框的那一块
  /// （钉回原位用）裁过就不对了，清掉
  func update(
    _ id: UUID, annotations: [Annotation], composed: CGImage, original: CGImage? = nil,
    cropped: Bool = false
  ) {
    if cropped, let original {
      return updateCropped(id, annotations: annotations, composed: composed, original: original)
    }
    let hasMosaic = annotations.contains { $0.tool == .mosaic }
    guard let index = items.firstIndex(where: { $0.id == id }),
      hasMosaic || items[index].annotations != annotations
    else { return }
    let scale = items[index].scale
    store(id, annotations: annotations)
    // 这几步之间可能又改了一回（识字不关窗口，接着改再拷贝）、或者整条删了：只认最后那次，删了的别留孤儿文件
    let edit = UUID()
    edits[id] = edit
    let isLatest = { [weak self] in self?.edits[id] == edit && self?.item(id) != nil }
    Task {
      defer { if edits[id] == edit { edits[id] = nil } }
      var baked: Data?
      if hasMosaic {
        guard let base = await resolved(original, id),
          let png = await ScreenshotOutput.png(
            Self.bakingMosaics(base, annotations: annotations, scale: scale).image, scale: scale),
          isLatest(), await Self.write(png, to: url(for: id))
        else { return }
        originalRewritten(id)
        // 写的这一会儿整条删了：删文件的那一下可能比这次写早，别留孤儿原图
        guard item(id) != nil else {
          try? FileManager.default.removeItem(at: url(for: id))
          return
        }
        baked = png
      }
      guard let small = await Self.thumbnail(of: composed), isLatest(),
        await Self.write(small, to: thumbnailURL(for: id))
      else {
        // 缩略图没写成：原图已经打好码的照样把码从标注里拿掉（仍是最后一次改的话）
        if let baked, isLatest() {
          let thumbnail = (try? thumbnailURL(for: id).resourceValues(forKeys: [.fileSizeKey]))?
            .fileSize
          commitBaked(id, annotations, bytes: baked.count + (thumbnail ?? 0))
        }
        return
      }
      guard item(id) != nil else {
        try? FileManager.default.removeItem(at: thumbnailURL(for: id))
        return
      }
      guard edits[id] == edit else { return }
      if let baked { commitBaked(id, annotations, bytes: baked.count + small.count) }
      onThumbnailChanged(id)
    }
  }

  /// 裁过的回写（update 的 cropped）：原图（打好码）→ 缩略图 → 一条 UPDATE 换标注、尺寸、占用，清掉框
  private func updateCropped(
    _ id: UUID, annotations: [Annotation], composed: CGImage, original: CGImage
  ) {
    guard let index = items.firstIndex(where: { $0.id == id }) else { return }
    let scale = items[index].scale
    let edit = UUID()
    edits[id] = edit
    let isLatest = { [weak self] in self?.edits[id] == edit && self?.item(id) != nil }
    Task {
      defer { if edits[id] == edit { edits[id] = nil } }
      let baked = Self.bakingMosaics(original, annotations: annotations, scale: scale)
      guard let png = await ScreenshotOutput.png(baked.image, scale: scale), isLatest(),
        await Self.write(png, to: url(for: id))
      else { return }
      originalRewritten(id)
      guard item(id) != nil else {
        try? FileManager.default.removeItem(at: url(for: id))
        return
      }
      let small = await Self.thumbnail(of: composed)
      if let small { _ = await Self.write(small, to: thumbnailURL(for: id)) }
      guard isLatest(), let index = items.firstIndex(where: { $0.id == id }) else { return }
      let size = CGSize(width: baked.image.width, height: baked.image.height)
      items[index].pixelSize = size
      items[index].frame = nil
      items[index].isWindow = false  // 裁过：四周的阴影留边不在了
      try? db.execute(
        "UPDATE shots SET pixel_width = ?, pixel_height = ?, frame = NULL, window = NULL WHERE id = ?",
        [Int(size.width), Int(size.height), id.uuidString])
      store(id, annotations: baked.annotations, bytes: png.count + (small?.count ?? 0))
      onThumbnailChanged(id)
    }
  }

  /// 改标注时排着的最后那一次（按编号；update 的几步异步写盘只认它，做完清掉——单测等它清掉）
  @ObservationIgnored private(set) var edits: [UUID: UUID] = [:]
  /// 每一条的标注改过几回（拖出去的那份做到一半标注变了，按它认，不按标注比：打完码又拿掉马赛克，标注会变回原样）
  @ObservationIgnored private var versions: [UUID: Int] = [:]

  /// 记下新标注：内存、库，拖出去的那份不再用（下次重做；文件不删，见 dragFile）
  private func store(_ id: UUID, annotations: [Annotation], bytes: Int? = nil) {
    guard let index = items.firstIndex(where: { $0.id == id }) else { return }
    var item = items[index]
    item.annotations = annotations
    item.bytes = bytes ?? item.bytes
    items[index] = item
    try? db.execute(
      "UPDATE shots SET annotations = ?, bytes = ? WHERE id = ?",
      [Self.encode(annotations), item.bytes, id.uuidString])
    dragFiles[id] = nil
    versions[id, default: 0] += 1
  }

  /// 原图打好了码：马赛克从标注里拿掉，占用换成新原图 + 缩略图（同一条 UPDATE）
  private func commitBaked(_ id: UUID, _ annotations: [Annotation], bytes: Int) {
    store(id, annotations: annotations.filter { $0.tool != .mosaic }, bytes: bytes)
  }

  /// 盘上的原图刚换成新的（打了码、裁过）：紧跟着写盘做，不等后面落不落得了标注（第七轮体检 N2 评审：原来放在落标注那一步，
  /// 中途又改了一回、提前 return 时，盘上已经打码 / 裁过，库里还是旧图的字）。版本加一——这之前开始读旧图的识字、拖出去的那份
  /// 都不再认；认出来的字作废、排着照新图重识
  private func originalRewritten(_ id: UUID) {
    versions[id, default: 0] += 1
    forgetText(id)
  }

  /// 给了就用给的，没给读盘
  private func resolved(_ image: CGImage?, _ id: UUID) async -> CGImage? {
    if let image { return image }
    return await self.image(for: id)
  }

  /// 某一条的缩略图重做好了（历史窗口清掉它的缓存、重画那张卡）
  @ObservationIgnored var onThumbnailChanged: (UUID) -> Void = { _ in }

  /// 存过盘了 / 又钉了一次：历史里那条跟着记上
  func markSaved(_ id: UUID, to url: URL) {
    guard let index = items.firstIndex(where: { $0.id == id }) else { return }
    items[index].savedPath = url.path
    try? db.execute(
      "UPDATE shots SET saved_path = ? WHERE id = ?", [url.path, id.uuidString])
  }

  func markPinned(_ id: UUID) {
    guard let index = items.firstIndex(where: { $0.id == id }) else { return }
    let now = Date.now
    items[index].pinnedAt = now
    try? db.execute(
      "UPDATE shots SET pinned_at = ? WHERE id = ?",
      [now.timeIntervalSinceReferenceDate, id.uuidString])
  }

  // MARK: 拖出去

  /// 拖出去的那一份（历史窗口用它；晾衣绳先 await 它把截图那份备好，拖的那一下用 dragFileNow）。
  /// 都放在拖出目录里、每次一个新文件夹（ShotShelf.dragDirectory）。**用的时候不删**：拖进邮件、聊天的附件可能还在读
  /// （ShotShelf 的老规矩），留给下次启动时清空整个目录、换日时删一天以前的——改完标注、删掉一条只是不再用旧的那份。
  /// - 截图 / 长截图：**一律是历史里的原图 + 现在的标注**（第三轮体检 R2：原来存过的就拖存的那个文件，改完标注
  ///   拖出去的还是旧图）。存过的只借它的文件名。没画标注的直接克隆那张原图（不解码再编码：长截图整张解开要几百 MB）。
  ///   按设置存（存成 JPG、1 倍，产品体检 C6）：不是原样的 PNG 时不能克隆，照成品重编。
  ///   做好的记着（连同当时的格式），同一条、同一种格式再拖不重做。
  /// - 录屏 / 录音 / GIF：拖的那一下才克隆（dragFileNow；R3：晾衣绳允许拖进废纸篓，拖原文件的话扔掉的就是用户的录像）。
  ///   不先备着：克隆和原文件共用数据块，用户删了原录像、空间要等克隆也没了才回来
  func dragFile(for item: Item) async -> URL? {
    if item.filePath != nil { return dragFileNow(for: item) }
    if let made = dragFileNow(for: item) { return made }
    let version = versions[item.id]
    let format = ScreenshotOutput.Format.current()
    let target = Self.freshFolder().appending(path: dragName(for: item, format: format))
    var cloned = false
    if item.annotations.isEmpty, format == .init() {
      cloned = await Self.cloneOriginal(url(for: item.id), scale: item.scale, to: target)
    }
    if !cloned {
      guard let image = await composed(item),
        let data = await ScreenshotOutput.encoded(image, scale: item.scale, as: format),
        await Self.write(data, to: target)
      else { return nil }
    }
    // 做的这一会儿删了、又改了标注：这份是旧的，不记（文件照旧不删）；改了的照新标注重做。按改过几回认，不按标注比：
    // 打码那一下标注先加上马赛克、原图打好码再拿掉，标注变回原样，但这份克隆的还是没打码的原图（E6）
    guard let now = self.item(item.id) else { return nil }
    guard versions[item.id] == version, now.annotations == item.annotations else {
      return await dragFile(for: now)
    }
    dragFiles[item.id] = (target, format)
    return target
  }

  /// 拖的那一下要的文件（同步：晾衣绳在鼠标拖动里调）。录制的当场克隆一份——克隆是常数时间；和拖出目录（临时目录）
  /// 不在同一块卷上、或者那块卷不能克隆时（录制存在外接盘 / U 盘上：设置 › 截图「快速保存到」选了它）给原文件，
  /// 调用方看 isDisposable 不许拖进废纸篓。
  /// 截图给已经做好的那份，还没做好（刚改完标注、还在做）是 nil
  func dragFileNow(for item: Item) -> URL? {
    if let path = item.filePath {
      guard FileManager.default.fileExists(atPath: path) else { return nil }
      let file = URL(filePath: path)
      return Self.clone(file, to: Self.freshFolder().appending(path: file.lastPathComponent))
        ?? file
    }
    guard let made = dragFiles[item.id], made.format == .current(),
      FileManager.default.fileExists(atPath: made.url.path)
    else { return nil }
    return made.url
  }

  /// 截图拖出去叫什么：存过的借它的文件名，没存过的照快速保存起；扩展名跟现在存成的格式（C6）
  func dragName(for item: Item, format: ScreenshotOutput.Format = .current()) -> String {
    item.savedPath.map { format.named(($0 as NSString).lastPathComponent) }
      ?? ScreenshotOutput.availableURL(
        in: ShotShelf.dragDirectory,
        name: ShotFileName.name(rule: ShotFileName.rule(), date: item.createdAt, app: item.source),
        ext: format.ext
      ).lastPathComponent
  }

  /// 历史窗口网格里拖的那一下，每条一份（多选时整批一起拖，ShotHistoryModel.beginDrag 起 AppKit 拖放会话）：
  /// 手头有文件的直接给文件——录制的当场克隆、拖过的那份、没画标注的截图当场克隆原图，都是常数时间；
  /// 有标注、还没合成过的给一个文件承诺，放下那一刻才合成（同 dragProvider：不在按下去拖的那一下卡住）。
  /// 录制的文件已经不在了给 nil
  func dragWriter(for item: Item) -> (any NSPasteboardWriting)? {
    let item = self.item(item.id) ?? item  // 按现在的标注（正在打码时马赛克还在标注里，不克隆没打码的原图）
    if let url = dragFileNow(for: item) { return url as NSURL }
    guard item.filePath == nil else { return nil }
    let format = ScreenshotOutput.Format.current()
    if item.annotations.isEmpty, format == .init() {
      let target = Self.freshFolder().appending(path: dragName(for: item, format: format))
      if Self.cloneOriginalNow(url(for: item.id), scale: item.scale, to: target) {
        dragFiles[item.id] = (target, format)
        return target as NSURL
      }
    }
    let promise = ShotPromise(item: item, history: self)
    let provider = NSFilePromiseProvider(fileType: format.type.identifier, delegate: promise)
    provider.userInfo = promise  // 代理是弱引用，靠它留住
    return provider
  }

  /// 拖出目录里一个新文件夹（还没建，写的时候建）：名字照用户的 / 照快速保存，各放各的不撞名
  nonisolated static func freshFolder() -> URL {
    ShotShelf.dragDirectory.appending(path: UUID().uuidString)
  }

  /// 是拖出目录里的那一份（克隆、现合成的），不是用户自己的文件：只有它许拖进废纸篓（R3）
  nonisolated static func isDisposable(_ url: URL) -> Bool {
    url.standardizedFileURL.path.hasPrefix(ShotShelf.dragDirectory.standardizedFileURL.path + "/")
  }

  /// 写临时文件、缩略图（几 MB 到几十 MB，不在主线程写）
  @concurrent nonisolated static func write(_ png: Data, to url: URL) async -> Bool {
    try? FileManager.default.createDirectory(
      at: url.deletingLastPathComponent(), withIntermediateDirectories: true)
    return (try? png.write(to: url, options: .atomic)) != nil
  }

  /// 用户自己的文件克隆到拖出目录（R3）。只在和拖出目录同一块、能克隆的卷上做：APFS 上 copyItem 就是克隆，常数时间、
  /// 不占地方；别的卷上它会整个拷一遍（几个 GB 的录像拖一下要等很久），这时给 nil
  nonisolated static func clone(_ file: URL, to target: URL) -> URL? {
    let root = ShotShelf.dragDirectory
    guard
      (try? FileManager.default.createDirectory(at: root, withIntermediateDirectories: true))
        != nil,
      let source = try? file.resourceValues(forKeys: [
        .volumeIdentifierKey, .volumeSupportsFileCloningKey,
      ]),
      source.volumeSupportsFileCloning == true,
      let volume = source.volumeIdentifier,
      volume.isEqual((try? root.resourceValues(forKeys: [.volumeIdentifierKey]))?.volumeIdentifier),
      (try? FileManager.default.createDirectory(
        at: target.deletingLastPathComponent(), withIntermediateDirectories: true)) != nil,
      (try? FileManager.default.copyItem(at: file, to: target)) != nil
    else { return nil }
    return target
  }

  /// 没画标注的截图：历史里那张原图就是成品，克隆过去。这一版之前记的原图按 72 DPI 存的（拷贝 / 存储的那份是
  /// 72 × 倍率），克隆过去别的 App 会按两倍大显示——DPI 对不上的返回 false，调用方照旧重编
  @concurrent nonisolated static func cloneOriginal(_ source: URL, scale: CGFloat, to target: URL)
    async -> Bool
  {
    cloneOriginalNow(source, scale: scale, to: target)
  }

  /// 同上，当场做（只读文件头再克隆，常数时间：拖的那一下用）
  nonisolated static func cloneOriginalNow(_ source: URL, scale: CGFloat, to target: URL) -> Bool {
    guard let image = CGImageSourceCreateWithURL(source as CFURL, nil),
      let properties = CGImageSourceCopyPropertiesAtIndex(image, 0, nil) as? [CFString: Any],
      let dpi = properties[kCGImagePropertyDPIWidth] as? Double, abs(dpi - 72 * scale) < 0.5
    else { return false }
    return clone(source, to: target) != nil
  }

  /// 拖出去给别的 App 的那一份（历史窗口用；晾衣绳走 AppKit 的拖拽会话，直接用 dragFile）。
  /// **文件是落到别人手上那一刻才做的**：历史里成百上千条，不像绳子上那 8 张能先备好
  func dragProvider(for item: Item) -> NSItemProvider {
    let provider = NSItemProvider()
    // 自己写上，不是每次都有；截图的叫法同拖出去的那份（扩展名跟存成的格式，C6）
    provider.suggestedName =
      item.filePath.map { ($0 as NSString).lastPathComponent } ?? dragName(for: item)
    let type =
      item.filePath.flatMap { UTType(filenameExtension: ($0 as NSString).pathExtension) }
      ?? ScreenshotOutput.Format.current().type
    provider.registerFileRepresentation(
      for: type, visibility: .all, openInPlace: false
    ) { [weak self] completion in
      // 系统给的回调没标 sending，挪进 Task 里编译器拦（Mutex 也装不进去：初值要 sending，第五轮体检 H3 实测；mac-native §3
      // 写明的例外）；只在主 actor 上调一次，安全
      nonisolated(unsafe) let finish = completion
      Task { @MainActor in
        guard let url = await self?.dragFile(for: item) else {
          return finish(nil, false, CocoaError(.fileNoSuchFile))
        }
        finish(url, false, nil)
      }
      return nil
    }
    return provider
  }

  /// 已经做好的截图那几份（按 id，都在拖出目录里）和做的时候的格式：同一条、同一种格式拖第二次不重做
  @ObservationIgnored private var dragFiles: [UUID: (url: URL, format: ScreenshotOutput.Format)] =
    [:]

  // MARK: 读

  /// 原图（用时才读盘，解码在主线程外；录制的那几条没有原图）
  func image(for id: UUID) async -> CGImage? { await Self.decode(url(for: id)) }

  /// 原图的 PNG 原样读出来（读盘在主线程外）：没画标注的那条拷贝时直接放进剪贴板，不解码再编一遍——5K 编一遍
  /// 0.25–0.4 s，岛上的「已复制」跟着晚（2026-12-11）。存的时候就是按 72 × 倍率的 DPI 编的，和重编出来的一样
  func originalPNG(for id: UUID) async -> Data? { await Self.read(url(for: id)) }

  /// 成品图（原图 + 标注）：没画标注就是原图本身，不白渲一遍（拍板 A1、C2）。
  /// 拷贝 / 存储 / 钉图、拖出去都走它。读原图在主线程外，合成在主线程（Annotation.render 是 MainActor 的）
  func composed(_ item: Item) async -> CGImage? {
    guard let original = await image(for: item.id) else { return nil }
    return Self.compose(original, annotations: item.annotations, scale: item.scale)
  }

  /// 纯函数：把标注画到原图上（标注的坐标是这张图的点坐标）。
  /// Annotation.render 是 MainActor 的（它只碰图和路径，没有共享状态）：这里留在主 actor 上
  static func compose(
    _ original: CGImage, annotations: [Annotation], scale: CGFloat
  ) -> CGImage {
    guard !annotations.isEmpty else { return original }
    let pixels = CGRect(x: 0, y: 0, width: original.width, height: original.height)
    let points = CGSize(
      width: CGFloat(original.width) / scale, height: CGFloat(original.height) / scale)
    return Annotation.render(annotations, over: original, pixelRect: pixels, viewSize: points)
      ?? original
  }

  /// 缩略图（读盘解码在主线程外）
  func thumbnail(for id: UUID) async -> CGImage? { await Self.decode(thumbnailURL(for: id)) }

  /// 这一条存过 / 录下来的那个文件还在不在（拍板 D2：不在了那一条照常能看能改）
  static func fileExists(_ item: Item) -> Bool {
    guard let path = item.filePath ?? item.savedPath else { return false }
    return FileManager.default.fileExists(atPath: path)
  }

  /// 在访达中显示（历史窗口、晾衣绳共用）：只有存过盘（或录制的那几条）才有文件；没存过的那条
  /// 历史窗口里那一项是灰的，真点到了也说一声——只调 Island.announce（读屏播报）的话，看着就是
  /// 「点了没反应」（2026-10-26 用户手测报的）
  static func reveal(_ item: Item, notice: (String, Bool) -> Void) {
    guard let path = item.filePath ?? item.savedPath else {
      return notice(String(localized: "这张还没存成文件，先存储一下"), false)
    }
    guard fileExists(item) else { return notice(String(localized: "文件已经不在了"), true) }
    NSWorkspace.shared.activateFileViewerSelecting([URL(filePath: path)])
  }

  /// 多选「在访达中显示」：存过文件的那几条一起选中（一条都没有时说一声，同单条）
  static func reveal(_ items: [Item], notice: (String, Bool) -> Void) {
    guard items.count > 1 else {
      return items.first.map { reveal($0, notice: notice) } ?? ()
    }
    let urls =
      items
      .compactMap { $0.filePath ?? $0.savedPath }
      .filter { FileManager.default.fileExists(atPath: $0) }
      .map { URL(filePath: $0) }
    guard !urls.isEmpty else {
      return notice(String(localized: "这几条都还没存成文件，先存储一下"), false)
    }
    NSWorkspace.shared.activateFileViewerSelecting(urls)
  }

  /// 用默认 App 打开（录制的那几条）
  static func open(_ item: Item, notice: (String, Bool) -> Void) {
    guard let path = item.filePath, fileExists(item) else {
      return notice(String(localized: "文件已经不在了"), true)
    }
    NSWorkspace.shared.open(URL(filePath: path))
  }

  /// 「修剪…」（第七轮体检 N5；历史窗口、晾衣绳共用）：只有录屏有这一项（canTrim）。开修剪窗口，选好了照转 GIF / 压缩那条路
  /// （actions.convert → VideoJob：进度岛、结果岛，做好的修剪版记进历史；onLine 同 convert：从绳子上点的挂上绳子）
  static func trim(_ item: Item, actions: ShotActions, onLine: Bool = false) {
    guard let path = item.filePath, fileExists(item) else {
      return actions.notice(String(localized: "文件已经不在了"), true)
    }
    VideoTrimWindow.show(
      URL(filePath: path), notice: { actions.notice($0, true) },
      trimmed: { actions.convert(item, .trim($0), onLine) })
  }

  static func canTrim(_ item: Item) -> Bool { item.kind == .video && item.filePath != nil }

  /// 能不能转文字（插件「转文字」）：录屏、录音，有文件，插件添加着。纯函数（插件开没开传进来），配单测
  static func canTranscribe(_ item: Item, pluginOn: Bool = Feature.transcribe.isOn) -> Bool {
    pluginOn && (item.kind == .video || item.kind == .audio) && item.filePath != nil
  }

  func url(for id: UUID) -> URL { directory.appending(path: "\(id.uuidString).png") }

  func thumbnailURL(for id: UUID) -> URL { directory.appending(path: "\(id.uuidString)-t.png") }

  // MARK: 图里的字（第七轮体检 N2）

  /// 识不识图里的字：截图、长截图识；录屏、录音、GIF 不识（封面里的字搜到了也对不上那段录像）。
  /// ponytail: 存进库的字和剪贴板一样封顶 OCR.maxCharacters（4096 个字），长截图后面的字搜不到；要搜全就给历史另设一个大的上限
  /// （子进程的输出、库里一列都装得下），或者按屏分段识、分段存
  nonisolated static func readsText(_ kind: Kind) -> Bool { kind == .shot || kind == .scroll }

  /// 有一条等着识字了（新记了一条截图、原图换过要重识）：AppDelegate 排一轮空闲（shotTextReader）
  @ObservationIgnored var onTextPending: () -> Void = {}
  /// 正在识的那一条（同时只识一条）
  @ObservationIgnored private var readingText: UUID?
  /// 这次运行里识不成的（文件不在了、子进程和进程内都没识出来），不再试（同剪贴板的 ocrFailed；下次启动再试一回）
  @ObservationIgnored private var textFailed: Set<UUID> = []

  /// 下一条该识的（新的在前：刚截的先能搜）
  private var nextUnread: Item? {
    items.first { Self.readsText($0.kind) && $0.text == nil && !textFailed.contains($0.id) }
  }

  /// 识下一条还没识的，一次只识一条（旧的几百条也不一口气识完：AppDelegate 每闲下来一次才叫一次，见 shotTextReader）；
  /// 识完还有没识的就调 more 排下一轮。历史关着（isOn）时不识、不补。
  /// 识字和剪贴板后台识字同一条路：本 App 的可执行文件带 --ocr 起子进程（原图在 shots/ 里，OCR.helperRoots 认它）、
  /// .utility、模型被系统清掉时等它重编（OCR.helperTimeout）。**子进程不成不退回进程内**（fallback: false，评审）：长截图在
  /// 主进程里识峰值几百 MB、识字模型还留在主进程，补的是旧东西、不急，当这条识不成（下次启动再试）。recognize 只给单测换。
  /// 识的这一会儿原图换过（改了标注、打了码、裁了：versions 变了）或者整条删了，这次的结果不要，下一轮照新原图再识
  func readNextText(
    more: @escaping () -> Void = {},
    recognize: @escaping (URL) async -> String? = {
      await OCR.recognizeTextInHelper(in: $0, fallback: false)
    }
  ) {
    guard readingText == nil, isOn, let next = nextUnread else { return }
    readingText = next.id
    let version = versions[next.id]
    Task {
      let text = await recognize(url(for: next.id))
      readingText = nil
      if versions[next.id] == version, let index = items.firstIndex(where: { $0.id == next.id }) {
        if let text {
          items[index].text = text
          try? db.execute(
            "UPDATE shots SET ocr_text = ? WHERE id = ?", [text, next.id.uuidString])
        } else {
          textFailed.insert(next.id)
        }
      }
      if isOn, nextUnread != nil { more() }
    }
  }

  /// 原图换过了（马赛克打进去、裁过，originalRewritten）：认出来的字作废，排着重识
  private func forgetText(_ id: UUID) {
    textFailed.remove(id)
    if let index = items.firstIndex(where: { $0.id == id }), items[index].text != nil {
      items[index].text = nil
      try? db.execute("UPDATE shots SET ocr_text = NULL WHERE id = ?", [id.uuidString])
    }
    onTextPending()
  }

  // MARK: 删

  /// 用户删掉、还放得回来的那几批（2026-12-30）：记录当场出库，图先留着，undoRemove 放回来。隔 undoWindow 没再删、清空历史、
  /// 退出时真删；还没删就闪退的，下次启动 removeOrphans 当没有记录的图清掉
  @ObservationIgnored private var undoable: [[Item]] = []
  @ObservationIgnored private var forgetting: Task<Void, Never>?
  static let undoWindow = Duration.seconds(300)

  /// 删掉这几条：一个事务里删记录（第三轮体检 B9：原来每条各自提交），原图、缩略图在主线程外删。
  /// undoable：用户自己删的，图留一会儿（过期清理、清空历史的当场删）
  func remove(_ ids: [UUID], undoable keeps: Bool = false) {
    guard !ids.isEmpty else { return }
    let doomed = Set(ids)
    let batch = items.filter { doomed.contains($0.id) }
    items.removeAll { doomed.contains($0.id) }
    try? db.transaction {
      for id in ids { try? db.execute("DELETE FROM shots WHERE id = ?", [id.uuidString]) }
    }
    for id in ids {
      ShotThumbnails.shared.forget(id)
      dragFiles[id] = nil  // 拖出去的那份不删（见 dragFile）
      versions[id] = nil
      textFailed.remove(id)
    }
    if keeps {
      if !batch.isEmpty { undoable.append(batch) }
      forgetting?.cancel()
      forgetting = Task { [weak self] in
        try? await Task.sleep(for: Self.undoWindow)
        if !Task.isCancelled { self?.forgetRemoved() }
      }
    } else {
      let files = files(ids)
      Task { await Self.delete(files) }
    }
    onRemoved(ids)
  }

  /// 把最近删的那一批放回来，给出放回来的编号（没有能放回来的是空的）。不当场按上限清：刚放回来就被清掉等于没放
  func undoRemove() -> [UUID] {
    guard let batch = undoable.popLast() else { return [] }
    try? db.transaction { for item in batch { try? insert(item) } }
    items = (items + batch).sorted { $0.createdAt > $1.createdAt }
    if nextUnread != nil { onTextPending() }
    return batch.map(\.id)
  }

  /// 放不回来了：图真的删掉。quitting：退出那一刻后面的 Task 跑不到，当场删
  func forgetRemoved(quitting: Bool = false) {
    forgetting?.cancel()
    let files = files(undoable.joined().map(\.id))
    undoable = []
    guard !files.isEmpty else { return }
    if quitting {
      for file in files { try? FileManager.default.removeItem(at: file) }
    } else {
      Task { await Self.delete(files) }
    }
  }

  private func files(_ ids: [UUID]) -> [URL] {
    ids.flatMap { [url(for: $0), thumbnailURL(for: $0)] }
  }

  /// 目录里有、库里没有的原图和缩略图删掉：删到一半退出、写好图还没入库就闪退留下的，界面里看不到、也不算进上限（对标排查
  /// screenshot-A3）。启动时做一次，只删 cutoff 之前就有的。直接问库里有哪些编号，不看 items：它不含这一版不认识的种类
  /// （更新版本写的），照它删会把那几张的图删掉。一条记录都没有时不清：库丢了、重建成空的也是这样，图还能自己捡回来
  func removeOrphans(createdBefore cutoff: Date) {
    guard let ids = try? db.query("SELECT id FROM shots", row: { $0.text(0) }), !ids.isEmpty
    else { return }
    let directory = directory
    Task {
      await Self.removeOrphans(
        in: directory, keeping: Set(ids.compactMap { $0?.uppercased() }), createdBefore: cutoff)
    }
  }

  @concurrent nonisolated static func removeOrphans(
    in directory: URL, keeping ids: Set<String>, createdBefore cutoff: Date
  ) async {
    let files =
      (try? FileManager.default.contentsOfDirectory(
        at: directory, includingPropertiesForKeys: [.creationDateKey])) ?? []
    var removed = 0
    for file in files where file.pathExtension == "png" {
      var name = file.deletingPathExtension().lastPathComponent
      if name.hasSuffix("-t") { name.removeLast(2) }
      guard UUID(uuidString: name) != nil, !ids.contains(name.uppercased()),
        let created = try? file.resourceValues(forKeys: [.creationDateKey]).creationDate,
        created < cutoff, (try? FileManager.default.removeItem(at: file)) != nil
      else { continue }
      removed += 1
    }
    if removed > 0 { Log.screenshot.info("截图历史：清掉没有记录的图 \(removed) 个") }
  }

  /// 删掉了几条（晾衣绳把挂着的这几条取下，R10）
  @ObservationIgnored var onRemoved: ([UUID]) -> Void = { _ in }

  @concurrent nonisolated private static func delete(_ files: [URL]) async {
    for file in files { try? FileManager.default.removeItem(at: file) }
  }

  /// 设置里的「现在清空」（第 4 批）：记录和图都删掉，录制的文件不动（它归快速保存的文件夹管）
  func clear() {
    remove(items.map(\.id))
    forgetRemoved()
  }

  /// 过期的、超总量的清掉（每次记一条之后、换日时、设置里改了上限后跑一遍）
  func prune() {
    remove(
      Self.stale(
        items, now: .now, days: defaults.integer(forKey: Prefs.shotHistoryDays),
        limit: defaults.integer(forKey: Prefs.shotHistoryMegabytes) * 1024 * 1024))
  }

  /// 上限改成这样会清掉几条（设置里改之前先问，第四轮体检 E24；和 prune 同一套条件干跑）
  func pruneCount(days: Int, megabytes: Int) -> Int {
    Self.stale(items, now: .now, days: days, limit: megabytes * 1024 * 1024).count
  }

  /// 该删哪些：过期的（days > 0 时），以及从新到旧累计超过 limit 之后的那些（limit > 0 时）。
  /// 最新那条不按总量删——上限设得比一张图还小的话，刚截完就没了。纯函数，配单测
  static func stale(_ items: [Item], now: Date, days: Int, limit: Int) -> [UUID] {
    var doomed: [UUID] = []
    var total = 0
    let cutoff = days > 0 ? now.addingTimeInterval(-Double(days) * 86400) : .distantPast
    for (index, item) in items.sorted(by: { $0.createdAt > $1.createdAt }).enumerated() {
      if item.createdAt < cutoff {
        doomed.append(item.id)
        continue
      }
      total += item.bytes
      if limit > 0, total > limit, index > 0 { doomed.append(item.id) }
    }
    return doomed
  }

  /// 截图自检直接摆几条（不写盘、不入库）
  func seed(_ items: [Item]) { self.items = items }

  // MARK: 库

  private func add(_ item: Item) {
    items.insert(item, at: 0)
    try? insert(item)
    prune()
    if Self.readsText(item.kind) { onTextPending() }
  }

  private func insert(_ item: Item) throws {
    try db.execute(
      """
      INSERT INTO shots(id, kind, created_at, pixel_width, pixel_height, scale, source_name,
        saved_path, file_path, annotations, pinned_at, bytes, frame, window, ocr_text)
      VALUES(?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
      """,
      [
        item.id.uuidString, item.kind.rawValue, item.createdAt.timeIntervalSinceReferenceDate,
        Int(item.pixelSize.width), Int(item.pixelSize.height), Double(item.scale), item.source,
        item.savedPath, item.filePath, Self.encode(item.annotations),
        item.pinnedAt?.timeIntervalSinceReferenceDate, item.bytes,
        item.frame.map(NSStringFromRect), item.isWindow ? 1 : nil, item.text,
      ])
  }

  private func reload() throws {
    items = try db.query(
      """
      SELECT id, kind, created_at, pixel_width, pixel_height, scale, source_name, saved_path,
        file_path, annotations, pinned_at, bytes, frame, window, ocr_text FROM shots
      ORDER BY created_at DESC
      """
    ) { row -> Item? in
      guard let id = row.text(0).flatMap(UUID.init(uuidString:)),
        let kind = row.text(1).flatMap(Kind.init(rawValue:)), let created = row.double(2)
      else { return nil }
      return Item(
        id: id, kind: kind, createdAt: Date(timeIntervalSinceReferenceDate: created),
        pixelSize: CGSize(width: Int(row.int(3) ?? 0), height: Int(row.int(4) ?? 0)),
        scale: CGFloat(row.double(5) ?? 2), source: row.text(6), savedPath: row.text(7),
        filePath: row.text(8), annotations: row.text(9).flatMap(Self.decode) ?? [],
        pinnedAt: row.double(10).map(Date.init(timeIntervalSinceReferenceDate:)),
        frame: row.text(12).map(NSRectFromString), bytes: Int(row.int(11) ?? 0),
        isWindow: row.int(13) == 1, text: row.text(14))
    }.compactMap { $0 }
  }

  // MARK: 图和 JSON

  /// 原图 + 缩略图写盘，返回一共多少字节（写不成返回 nil）
  /// 原图写 <id>.png（png 是现成的就直接用），缩略图写 <id>-t.png——**缩略图画的是成品**（shown：原图 + 标注），
  /// 历史里一眼看到的就是最后那张的样子
  private func write(
    _ image: CGImage, png: Data? = nil, thumbnailOf shown: CGImage, scale: CGFloat, id: UUID
  ) async -> Int? {
    var encoded = png
    if encoded == nil { encoded = await ScreenshotOutput.png(image, scale: scale) }
    guard let encoded else { return nil }
    let small = await Self.thumbnail(of: shown)
    return await Self.writeFiles(
      png: encoded, to: url(for: id), thumbnail: small, to: thumbnailURL(for: id))
  }

  @concurrent nonisolated private static func writeFiles(
    png: Data, to full: URL, thumbnail: Data?, to thumb: URL
  ) async -> Int? {
    do {
      try png.write(to: full, options: .atomic)
      try thumbnail?.write(to: thumb, options: .atomic)
      return png.count + (thumbnail?.count ?? 0)
    } catch {
      return nil
    }
  }

  /// 缩略图：最长边 thumbnailSide（本来就小的不放大）
  @concurrent nonisolated private static func thumbnail(of image: CGImage) async -> Data? {
    let side = max(image.width, image.height)
    guard side > thumbnailSide else { return await ScreenshotOutput.png(image, scale: 1) }
    let ratio = Double(thumbnailSide) / Double(side)
    let size = CGSize(
      width: max(Int(Double(image.width) * ratio), 1),
      height: max(Int(Double(image.height) * ratio), 1))
    guard
      let context = CGContext(
        data: nil, width: Int(size.width), height: Int(size.height), bitsPerComponent: 8,
        bytesPerRow: 0, space: image.colorSpace ?? CGColorSpace(name: CGColorSpace.sRGB)!,
        bitmapInfo: CGImageAlphaInfo.premultipliedFirst.rawValue
          | CGBitmapInfo.byteOrder32Little.rawValue)
    else { return nil }
    context.interpolationQuality = .medium
    context.draw(image, in: CGRect(origin: .zero, size: size))
    guard let small = context.makeImage() else { return nil }
    return await ScreenshotOutput.png(small, scale: 1)
  }

  @concurrent nonisolated private static func read(_ url: URL) async -> Data? {
    try? Data(contentsOf: url)
  }

  /// 读盘、当场解码（kCGImageSourceShouldCacheImmediately：不然解码拖到第一次画的时候、又回到主线程上，同
  /// PinPanel.decode）
  @concurrent nonisolated private static func decode(_ url: URL) async -> CGImage? {
    guard let source = CGImageSourceCreateWithURL(url as CFURL, nil) else { return nil }
    return CGImageSourceCreateImageAtIndex(
      source, 0, [kCGImageSourceShouldCacheImmediately: true] as CFDictionary)
  }

  /// 标注 ↔ JSON（拍板 A1）。纯函数，配单测
  nonisolated static func encode(_ annotations: [Annotation]) -> String? {
    guard !annotations.isEmpty, let data = try? JSONEncoder().encode(annotations) else {
      return nil
    }
    return String(data: data, encoding: .utf8)
  }

  nonisolated static func decode(_ json: String) -> [Annotation]? {
    guard let data = json.data(using: .utf8) else { return nil }
    return try? JSONDecoder().decode([Annotation].self, from: data)
  }
}

/// 有标注、还没合成过的那条拖出去时的文件承诺（ShotHistory.dragWriter）：对方放下时给个位置，这里现合成
/// （dragFile，做好的记着），再拷到那个位置——同一块 APFS 卷上是克隆。拷贝在主线程外做
private final class ShotPromise: NSObject, NSFilePromiseProviderDelegate {
  let item: ShotHistory.Item
  weak var history: ShotHistory?

  init(item: ShotHistory.Item, history: ShotHistory) {
    self.item = item
    self.history = history
  }

  func filePromiseProvider(_ provider: NSFilePromiseProvider, fileNameForType fileType: String)
    -> String
  {
    history?.dragName(for: item)
      ?? ScreenshotOutput.fileNoun + "." + ScreenshotOutput.Format.current().ext
  }

  nonisolated func filePromiseProvider(
    _ provider: NSFilePromiseProvider, writePromiseTo url: URL,
    completionHandler: @escaping (Error?) -> Void
  ) {
    // 同 dragProvider：系统给的回调没标 sending，只在主 actor 上调一次
    nonisolated(unsafe) let finish = completionHandler
    Task { @MainActor in
      guard let made = await history?.dragFile(for: item) else {
        return finish(CocoaError(.fileNoSuchFile))
      }
      finish(await Self.copy(made, to: url))
    }
  }

  @concurrent nonisolated private static func copy(_ file: URL, to target: URL) async -> Error? {
    do {
      try FileManager.default.copyItem(at: file, to: target)
      return nil
    } catch {
      return error
    }
  }
}
