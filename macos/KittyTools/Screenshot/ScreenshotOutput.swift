// 截图的文件输出：PNG 编码（写 DPI，Retina 截图在预览里、粘贴后都按原来的大小显示）、⌘S 快速保存、另存为。
// 默认出 PNG（修旧版 JPEG 透明变黑、WebP 无视质量，§11 #45）；设置 › 截图 › 高级可以改成存 JPG（透明处铺白）、
// Retina 屏按 1 倍大小存（产品体检 C6，Format）：截图那条路上照旧先编一份原样的 PNG（历史、钉图、改标注要它），
// 落到盘上的那一刻（快速保存、另存为、拷贝成文件、拖出去、共享）才按 Format 换。重名追加序号，不覆盖（§11 #46）。
// 快速保存的目录 = 设置 › 截图「快速保存到」选的文件夹 → 系统截屏的存储位置 → 桌面（不存在的跳过）。
// 「另存为」不改它（体检 A28）：存储面板自己记住上次访问的文件夹。
// 拷贝成文件（设置 › 截图「截图拷贝为」，2026-11-06；存成 JPG 时是 JPG）：按下拷贝的那一刻剪贴板里就承诺好一个文件（FileOffer），
// 文件在拖出目录里，编码、写盘在后面做。

import AppKit
import Synchronization
import UniformTypeIdentifiers

enum ScreenshotOutput {
  /// 截图拷贝进剪贴板的是什么：图像，或者拖出目录里的这个 PNG 文件（设置 › 截图「截图拷贝为」）
  enum Copied {
    case image
    case file(URL)

    /// 刘海岛的小字：拷成文件时写文件名
    var detail: String? {
      guard case .file(let url) = self else { return nil }
      return url.lastPathComponent
    }
  }

  /// 拷贝成文件时那一份放哪：拖出目录（ShotShelf.dragDirectory）里一个新的子文件夹，各放各的不撞名；name 给了用给的
  /// （历史里存过的借存的文件名），没给照快速保存起「截图 日期 时间.png」（存成 JPG 时 .jpg）。**用的时候不删**：
  /// 对方可能过一会儿才粘（跨电脑的剪贴板工具粘的那一刻才来读），启动时清空、换日时删一天以前的
  /// （ShotShelf.purgeStaleDragFiles）。共享钉图时的那一份也放这里
  static func copyFileURL(
    name: String?, format: Format = .current(), app: String? = ShotFileName.frontApp
  ) -> URL {
    let folder = ShotShelf.dragDirectory.appending(path: UUID().uuidString)
    return name.map { folder.appending(path: $0) }
      ?? availableURL(
        in: folder, name: ShotFileName.name(rule: ShotFileName.rule(), date: .now, app: app),
        ext: format.ext)
  }

  /// 存出去的文件长什么样（产品体检 C6，设置 › 截图 › 高级「存成 JPG」「Retina 屏按 1 倍大小存」；默认都关 = 原大小的 PNG）。
  /// 管落到盘上的那几份：存储、快速保存、另存为、拖出去、拷贝成文件、共享；拷贝成图像只跟 1 倍（剪贴板里照旧放 PNG：
  /// 收图像的程序认 PNG / TIFF，JPG 不是都认），截图历史里留的原图不跟（要清晰）
  nonisolated struct Format: Equatable, Sendable {
    var jpeg = false
    var oneX = false

    static func current(_ defaults: UserDefaults = .standard) -> Format {
      Format(
        jpeg: defaults.bool(forKey: Prefs.screenshotSavesJPEG),
        oneX: defaults.bool(forKey: Prefs.screenshotSavesOneX))
    }

    var type: UTType { jpeg ? .jpeg : .png }
    var ext: String { jpeg ? "jpg" : "png" }

    /// 拷贝成图像时用的：只跟 1 倍
    var forClipboard: Format { Format(oneX: oneX) }

    /// 文件名换成这个格式的扩展名（借存过的文件名时：存的时候是 PNG、现在改成了 JPG）
    func named(_ name: String) -> String {
      (name as NSString).deletingPathExtension + "." + ext
    }
  }

  /// JPG 的质量：常用的 0.85（文件比 PNG 小一个数量级，字边上看不出毛刺）
  nonisolated static let jpegQuality = 0.85

  /// 按 format 编（白名单第 1 类，@concurrent）。scale 是像素 / 点
  @concurrent nonisolated static func encoded(_ image: CGImage, scale: CGFloat, as format: Format)
    async -> Data?
  {
    encode(image, scale: scale, as: format)
  }

  /// 同上，当场编（FileOffer 被读到时、单测）：1 倍时先高质量缩到点的大小，JPG 透明处铺白（窗口截图的阴影、圆角）
  nonisolated static func encode(_ image: CGImage, scale: CGFloat, as format: Format) -> Data? {
    guard format != Format() else { return encode(image, scale: scale) }
    let shrinks = format.oneX && scale > 1
    let width = shrinks ? max(1, Int((CGFloat(image.width) / scale).rounded())) : image.width
    let height = shrinks ? max(1, Int((CGFloat(image.height) / scale).rounded())) : image.height
    var output = image
    if shrinks || format.jpeg {
      guard let redrawn = redraw(image, width: width, height: height, opaque: format.jpeg) else {
        return nil
      }
      output = redrawn
    }
    let dpi = 72 * (shrinks ? 1 : scale)
    let data = NSMutableData()
    guard
      let destination = CGImageDestinationCreateWithData(
        data, format.type.identifier as CFString, 1, nil)
    else { return nil }
    var properties: [CFString: Any] = [
      kCGImagePropertyDPIWidth: dpi, kCGImagePropertyDPIHeight: dpi,
    ]
    if format.jpeg { properties[kCGImageDestinationLossyCompressionQuality] = jpegQuality }
    CGImageDestinationAddImage(destination, output, properties as CFDictionary)
    guard CGImageDestinationFinalize(destination) else { return nil }
    return data as Data
  }

  /// 编好的 PNG → 按 format 存出去的那份（默认原样给回）。倍率从 PNG 里写的 DPI 认（72 × 倍率，没写按 1）
  nonisolated static func exported(_ png: Data, as format: Format) -> Data? {
    guard format != Format() else { return png }
    guard let source = CGImageSourceCreateWithData(png as CFData, nil),
      let image = CGImageSourceCreateImageAtIndex(source, 0, nil)
    else { return nil }
    let properties = CGImageSourceCopyPropertiesAtIndex(source, 0, nil) as? [CFString: Any]
    let dpi = properties?[kCGImagePropertyDPIWidth] as? Double ?? 72
    return encode(image, scale: max(1, dpi / 72), as: format)
  }

  /// 同上，在主线程外（解码、重编是第 1 类）
  @concurrent nonisolated static func exporting(_ png: Data, as format: Format) async -> Data? {
    exported(png, as: format)
  }

  /// 画进一张新图：缩放用高质量插值；opaque 先铺白（JPG 没有透明，不铺的话透明处是黑的）
  nonisolated private static func redraw(_ image: CGImage, width: Int, height: Int, opaque: Bool)
    -> CGImage?
  {
    // 照原图的色彩空间画；8 位的画布建不起来（扩展范围的空间）就退到 sRGB
    let alpha: CGImageAlphaInfo = opaque ? .noneSkipLast : .premultipliedLast
    let spaces = [image.colorSpace, CGColorSpace(name: CGColorSpace.sRGB)].compactMap { $0 }
    guard
      let context = spaces.lazy.filter({ $0.model == .rgb }).compactMap({
        CGContext(
          data: nil, width: width, height: height, bitsPerComponent: 8, bytesPerRow: 0, space: $0,
          bitmapInfo: alpha.rawValue)
      }).first
    else { return nil }
    let rect = CGRect(x: 0, y: 0, width: width, height: height)
    context.interpolationQuality = .high
    if opaque {
      context.setFillColor(CGColor(srgbRed: 1, green: 1, blue: 1, alpha: 1))
      context.fill(rect)
    }
    context.draw(image, in: rect)
    return context.makeImage()
  }

  /// 编码成 PNG（白名单第 1 类，@concurrent）。scale 是像素 / 点，写成 DPI（2x → 144）
  @concurrent nonisolated static func png(_ image: CGImage, scale: CGFloat) async -> Data? {
    encode(image, scale: scale)
  }

  /// 同上，当场编（FileOffer 被读到、文件还没写好时用）
  nonisolated static func encode(_ image: CGImage, scale: CGFloat) -> Data? {
    let data = NSMutableData()
    guard
      let destination = CGImageDestinationCreateWithData(
        data, UTType.png.identifier as CFString, 1, nil)
    else { return nil }
    let dpi = 72 * scale
    CGImageDestinationAddImage(
      destination, image,
      [kCGImagePropertyDPIWidth: dpi, kCGImagePropertyDPIHeight: dpi] as CFDictionary)
    guard CGImageDestinationFinalize(destination) else { return nil }
    return data as Data
  }

  /// ponytail: 在主线程上看选的文件夹在不在（directory 的 fileExists）——开录时（AppDelegate.beginRecording / audioRecord
  /// 交给录制会话）、另存为面板起建议文件名时都在主线程上碰保存目录，网络盘卡住时会卡一下（第五轮体检 P2 只挪了收尾和
  /// 剩余空间）。升级路径：开录前 / 开面板前 await 一个 @concurrent 的 directory(saved:)，开录本来就是异步的
  static var saveDirectory: URL {
    directory(saved: UserDefaults.standard.string(forKey: Prefs.screenshotSaveDirectory))
  }

  /// 快速保存那一项的叫法（截图家族同一个，体检 B41；截图历史窗口也是，第四轮体检 U13）：存储到「桌面」——访达里的名字，
  /// 不写 Desktop
  static var saveTitle: String { String(localized: "存储到「\(saveFolderName)」") }

  /// 快速保存的文件夹在访达里的名字（「桌面」）：多选时「存储 3 项到「桌面」」也用它。**选过的不去问那个文件夹**
  /// （第五轮体检 P2：它可能在卡住的网络盘上，工具栏、钉图菜单、截图历史窗口每次重画都要这个名字）：读选的那一刻存下的
  /// 名字（0.10.0 及以前选的没存，启动时在主线程外补上，rememberSaveFolderName；补好之前先写路径最后一段）。
  /// 没选过的是系统截屏的存储位置（多半是桌面），现问。
  /// ponytail: 选的文件夹不在了（拔了移动硬盘）快速保存会退到系统的位置，这里照旧写选的那个名字；要准得在主线程外看它在不在。
  /// 没选过时系统截屏的位置（⌘⇧5 的选项里也能设成网络盘）照旧在主线程上现问（在不在 + 名字），设置页那一行同样；
  /// 升级路径：启动时 / 系统截屏位置变了时在主线程外问好记下（同 rememberSaveFolderName）
  static var saveFolderName: String {
    let defaults = UserDefaults.standard
    guard let path = defaults.string(forKey: Prefs.screenshotSaveDirectory) else {
      return FileManager.default.displayName(atPath: directory(saved: nil).path)
    }
    return defaults.string(forKey: Prefs.screenshotSaveDirectoryName)
      ?? (path as NSString).lastPathComponent
  }

  /// 一个文件夹在访达里的名字（「已保存到「桌面」」这类）：是选的快速保存文件夹就读存下的名字（P2），别的现问
  static func folderName(of folder: URL) -> String {
    let defaults = UserDefaults.standard
    if let saved = defaults.string(forKey: Prefs.screenshotSaveDirectory),
      let name = defaults.string(forKey: Prefs.screenshotSaveDirectoryName),
      URL(filePath: saved, directoryHint: .isDirectory).standardizedFileURL.path
        == folder.standardizedFileURL.path
    {
      return name
    }
    return FileManager.default.displayName(atPath: folder.path)
  }

  /// 选过快速保存的文件夹、却没存它的名字（0.10.0 及以前选的）：在主线程外问一次补上（启动时，AppDelegate）
  static func rememberSaveFolderName() {
    let defaults = UserDefaults.standard
    guard let path = defaults.string(forKey: Prefs.screenshotSaveDirectory),
      defaults.string(forKey: Prefs.screenshotSaveDirectoryName) == nil
    else { return }
    Task {
      let name = await displayName(of: path)
      // 问的时候换过文件夹（在设置里选了别的）就不写
      guard defaults.string(forKey: Prefs.screenshotSaveDirectory) == path else { return }
      defaults.set(name, forKey: Prefs.screenshotSaveDirectoryName)
    }
  }

  /// 文件夹在访达里的名字（保存目录可能在卡住的网络盘上，不在主线程问，P2）
  @concurrent nonisolated static func displayName(of path: String) async -> String {
    FileManager.default.displayName(atPath: path)
  }

  /// saved：设置里选的文件夹（没选过 = nil）。已不存在的目录（拔掉的移动硬盘等）跳过，往下退。
  /// 要查文件夹在不在（可能在卡住的网络盘上）：快速保存在主线程外调它（quickSave）
  nonisolated static func directory(saved: String?) -> URL {
    let candidates = [
      saved,
      UserDefaults(suiteName: "com.apple.screencapture")?.string(forKey: "location").map {
        ($0 as NSString).expandingTildeInPath
      },
    ]
    for case let path? in candidates {
      var isDirectory: ObjCBool = false
      if FileManager.default.fileExists(atPath: path, isDirectory: &isDirectory),
        isDirectory.boolValue
      {
        return URL(filePath: path, directoryHint: .isDirectory)
      }
    }
    return .desktopDirectory
  }

  /// 「截图 2026-09-24 22.46.10.png」；已有同名文件就追加「 2」「 3」…。录屏传「录屏」「mp4」（同一个快速保存目录）。
  /// 前缀跟起名那一刻的界面语言（英文「Screenshot 2026-09-24 22.46.10.png」；起好的名字之后不再比对，旧文件照样认）。
  /// 纯函数（只查文件是否存在），配单测
  nonisolated static func availableURL(
    in directory: URL, date: Date = .now, prefix: String = fileNoun, ext: String = "png"
  ) -> URL {
    availableURL(in: directory, name: "\(prefix) \(date.formatted(stamp))", ext: ext)
  }

  /// 文件名里的「2026-09-24 22.46.10」：公历、24 小时，不跟界面语言和系统的日历
  nonisolated static var stamp: Date.VerbatimFormatStyle {
    Date.VerbatimFormatStyle(
      format:
        "\(year: .defaultDigits)-\(month: .twoDigits)-\(day: .twoDigits) \(hour: .twoDigits(clock: .twentyFourHour, hourCycle: .zeroBased)).\(minute: .twoDigits).\(second: .twoDigits)",
      timeZone: .current, calendar: Calendar(identifier: .gregorian))
  }

  /// 起好的名字（不带扩展名）在这个文件夹里还空着的那个：同名就追加「 2」「 3」…
  nonisolated static func availableURL(in directory: URL, name base: String, ext: String) -> URL {
    var url = directory.appending(path: "\(base).\(ext)")
    var index = 2
    while FileManager.default.fileExists(atPath: url.path) {
      url = directory.appending(path: "\(base) \(index).\(ext)")
      index += 1
    }
    return url
  }

  /// 截图文件名的前缀（「截图 日期 时间.png」）：和页名「截图」分开，英文写法不一样
  nonisolated static var fileNoun: String {
    String(
      localized: "shot.fileName", defaultValue: "截图",
      comment: "截图的默认文件名前缀：「截图 2026-09-24 22.46.10.png」")
  }

  /// ⌘S：存进快速保存目录（首次写桌面 / 下载等目录时系统会问一次文件夹访问授权）。
  /// 看保存目录在不在、起名、写盘一起在主线程外（第四轮体检 F4：用户另选的文件夹可能在卡住的网络盘上，mac-native §3）。
  /// 不覆盖（.withoutOverwriting）：同一秒里连存两张，后一张起到了同一个名字的话写的时候报错，重新起名（最多试几次）
  /// 存出去的是 format 那样的（存成 JPG、1 倍，C6）：换格式也在主线程外
  @discardableResult
  @concurrent nonisolated static func quickSave(
    _ png: Data, as format: Format, name: String
  ) async throws -> URL {
    let folder = directory(
      saved: UserDefaults.standard.string(forKey: Prefs.screenshotSaveDirectory))
    guard let data = exported(png, as: format) else { throw CocoaError(.fileWriteUnknown) }
    for attempt in 1...5 {
      let url = availableURL(in: folder, name: name, ext: format.ext)
      do {
        try data.write(to: url, options: .withoutOverwriting)
        return url
      } catch CocoaError.fileWriteFileExists where attempt < 5 {
        continue
      }
    }
    throw CocoaError(.fileWriteFileExists)
  }

  /// 写文件（截图的快速保存、另存为，第四轮体检 F4）：用户选的文件夹可能在网络盘上，不在主线程写
  @concurrent nonisolated static func write(_ data: Data, to url: URL, options: Data.WritingOptions)
    async throws
  {
    try data.write(to: url, options: options)
  }

  /// 没有写权限（文件夹授权被拒、只读的文件夹）：岛上给「去授权」「更改保存位置」（第四轮体检 U7）。纯函数，配单测
  nonisolated static func isPermissionDenied(_ error: any Error) -> Bool {
    let error = error as NSError
    if error.domain == NSCocoaErrorDomain,
      [CocoaError.fileWriteNoPermission.rawValue, CocoaError.fileReadNoPermission.rawValue]
        .contains(error.code)
    {
      return true
    }
    if error.domain == NSPOSIXErrorDomain, [Int(EPERM), Int(EACCES)].contains(error.code) {
      return true
    }
    return (error.userInfo[NSUnderlyingErrorKey] as? NSError).map(isPermissionDenied) ?? false
  }

  /// 另存为：遮罩已收起。激活本 App、面板提到最前、存完把前台还给原来的 App 都在 FilePanel 里。不设 directoryURL：
  /// 存储面板按 App 记住上次访问的文件夹（系统行为）；选的文件夹也不记成快速保存的目录（体检 A28，同 ⌘⇧5）。
  /// 用不模态的 begin 而不是 runModal：runModal 在主 actor 的任务里会卡住其它主线程任务（流式译文、截图热键）。
  /// 返回存到的文件（取消时为 nil）
  /// 存的是 format 那样的（C6）：面板只给这一种类型
  @discardableResult
  static func saveAs(_ png: Data, as format: Format, name: String) async throws -> URL? {
    let panel = NSSavePanel()
    panel.allowedContentTypes = [format.type]
    panel.canCreateDirectories = true
    // ponytail: 建议文件名在主线程上起（saveDirectory 看在不在 + availableURL 查重名），保存目录在卡住的网络盘上时会卡一下
    // 才出面板；升级路径：在主线程外起好名字再开面板
    panel.nameFieldStringValue =
      availableURL(in: saveDirectory, name: name, ext: format.ext).lastPathComponent
    // 本 App 不在前台（截图遮罩、钉图都不激活）：激活、提到最前、关掉后还回去都在 FilePanel 里
    let response = await FilePanel.begin(panel)
    guard response == .OK, let url = panel.url else { return nil }
    guard let data = await exporting(png, as: format) else { throw CocoaError(.fileWriteUnknown) }
    try await write(data, to: url, options: .atomic)
    return url
  }
}

extension ScreenshotOutput {
  /// 截图拷贝成 PNG 文件：按下拷贝的那一刻就把剪贴板写好——剪贴板里承诺一个文件 URL，谁来读才给；PNG 编码、写盘在后面做
  /// （fulfill），赶在写好之前来读的当场编码写好再给。**一次拷贝只写一次剪贴板。**
  /// 为什么（2026-11-06 用户用 USB 对拷线实测）：原来等编码完才写剪贴板，按 ⌘C 拷传不过去、点按钮能传——对拷线的软件按下 ⌘C
  /// 后很快就去读剪贴板，读到的还是旧的；改成写完再补写两遍，连点按钮也传不过去了（短时间里连着变几次它就乱了）。
  /// 所以像别的 App 的 ⌘C 一样：按下时就写好、只写一次。
  /// 提供数据的回调可能不在主线程（SDK 标了 nonisolated），整个类型 nonisolated，没写好的那一份放在 Mutex 里
  nonisolated final class FileOffer: NSObject, NSPasteboardItemDataProvider, Sendable {
    enum Source: Sendable {
      case image(CGImage, scale: CGFloat)
      case png(Data)
    }

    let url: URL
    /// 文件存成什么样（存成 JPG、1 倍，C6；按下拷贝那一刻的设置）
    let format: Format
    /// 还没写到盘上的那一份；写好了是 nil（同时放掉图）
    private let pending: Mutex<Source?>

    init(url: URL, source: Source, format: Format) {
      self.url = url
      self.format = format
      pending = Mutex(source)
    }

    /// 后台编好了：用这份写盘（来读时已经当场写过就不再写）。写好了（或早就写好了）返回 true
    @concurrent func fulfill(_ png: Data) async -> Bool {
      write { [format] _ in ScreenshotOutput.exported(png, as: format) }
    }

    func pasteboard(
      _ pasteboard: NSPasteboard?, item: NSPasteboardItem,
      provideDataForType type: NSPasteboard.PasteboardType
    ) {
      // 有人来读、还没写好：当场编码写（只有赶在后台编完之前来读才碰得上，几十到几百毫秒）。写不成就不给
      let written = write { [format] source in
        switch source {
        case .png(let data): ScreenshotOutput.exported(data, as: format)
        case .image(let image, let scale): ScreenshotOutput.encode(image, scale: scale, as: format)
        }
      }
      if written { item.setString(url.absoluteString, forType: type) }
    }

    /// 没写过才写；拿不到数据、写不成返回 false，留着下次再试
    private func write(_ data: (Source) -> Data?) -> Bool {
      pending.withLock { pending in
        guard let source = pending else { return true }
        guard let png = data(source) else { return false }
        try? FileManager.default.createDirectory(
          at: url.deletingLastPathComponent(), withIntermediateDirectories: true)
        guard (try? png.write(to: url, options: .atomic)) != nil else { return false }
        pending = nil
        return true
      }
    }
  }
}
