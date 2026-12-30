// 截图历史（第 1 批）的单测：标注的编解码（十种工具一条不漏地回来）、记一条 / 读回来 / 改标注 / 删、
// 过期和超总量的清理、开关关掉时不记。都在临时目录里跑，不碰用户的数据目录。

import AppKit
import Carbon.HIToolbox
import SwiftUI
import Testing
import UniformTypeIdentifiers

@testable import KittyTools

@MainActor
struct ShotHistoryTests {
  /// 临时目录里的一套库（用完删掉）
  private func makeHistory() throws -> (history: ShotHistory, directory: URL) {
    let root = FileManager.default.temporaryDirectory.appending(
      path: "kitty-shots-\(UUID().uuidString)")
    try FileManager.default.createDirectory(at: root, withIntermediateDirectories: true)
    let db = try Database(path: root.appending(path: "test.sqlite").path)
    let history = try ShotHistory(db: db, directory: root.appending(path: "shots"))
    // 偏好域放在这套库的临时目录里（同 TestDefaults），调用方删目录时一起删掉
    let defaults = try #require(UserDefaults(suiteName: root.appending(path: "prefs").path))
    defaults.set(true, forKey: Prefs.shotHistory)
    history.defaults = defaults
    return (history, root)
  }

  /// 等到 done 成立（主线程外删文件、写缩略图都是异步的；最多等一秒）
  private func waitUntil(_ done: () -> Bool) async throws {
    for _ in 0..<40 where !done() {
      try await Task.sleep(for: .milliseconds(25))
    }
  }

  /// 改标注：成品照标注窗口那样合成好了再给（update 不再自己读原图重合成）
  private func update(
    _ history: ShotHistory, _ id: UUID, _ annotations: [Annotation]
  ) async throws {
    let original = try #require(await history.image(for: id))
    let item = try #require(history.item(id))
    history.update(
      id, annotations: annotations,
      composed: ShotHistory.compose(original, annotations: annotations, scale: item.scale))
  }

  private func image(
    width: Int = 400, height: Int = 300, tint: CGColor = CGColor(gray: 0.6, alpha: 1)
  ) -> CGImage {
    let context = CGContext(
      data: nil, width: width, height: height, bitsPerComponent: 8, bytesPerRow: 0,
      space: CGColorSpace(name: CGColorSpace.sRGB)!,
      bitmapInfo: CGImageAlphaInfo.premultipliedFirst.rawValue
        | CGBitmapInfo.byteOrder32Little.rawValue)!
    context.setFillColor(tint)
    context.fill(CGRect(x: 0, y: 0, width: width, height: height))
    return context.makeImage()!
  }

  /// 整张图平均下来有多红（0…1：红减去绿蓝的平均）
  private static func redness(of image: CGImage) -> Double {
    let context = CGContext(
      data: nil, width: 1, height: 1, bitsPerComponent: 8, bytesPerRow: 0,
      space: CGColorSpace(name: CGColorSpace.sRGB)!,
      bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)!
    context.interpolationQuality = .medium
    context.draw(image, in: CGRect(x: 0, y: 0, width: 1, height: 1))
    let pixel = context.data!.assumingMemoryBound(to: UInt8.self)
    return (Double(pixel[0]) - (Double(pixel[1]) + Double(pixel[2])) / 2) / 255
  }

  /// 拖出去的那份读回来
  private func dragged(_ history: ShotHistory, _ id: UUID) async throws -> (URL, CGImage) {
    let item = try #require(history.item(id))
    let url = try #require(await history.dragFile(for: item))
    let source = try #require(CGImageSourceCreateWithURL(url as CFURL, nil))
    return (url, try #require(CGImageSourceCreateImageAtIndex(source, 0, nil)))
  }

  /// 十种工具存成 JSON 再读回来，一模一样（拍板 A1 的根基；这些 case 名进了磁盘）
  @Test func annotationsSurviveJSON() throws {
    let all: [Annotation] = [
      Annotation(
        shape: .rectangle(CGRect(x: 1, y: 2, width: 30, height: 40)),
        style: Annotation.Style(color: .red, weight: .small, option: 1)),
      Annotation(shape: .ellipse(CGRect(x: 5, y: 6, width: 70, height: 80))),
      Annotation(
        shape: .arrow(
          from: CGPoint(x: 1, y: 2), to: CGPoint(x: 9, y: 9), bend: CGVector(dx: 0.1, dy: -0.2))),
      Annotation(shape: .line(from: CGPoint(x: 3, y: 4), to: CGPoint(x: 5, y: 6))),
      Annotation(shape: .pen([CGPoint(x: 1, y: 1), CGPoint(x: 2, y: 2), CGPoint(x: 3, y: 1)])),
      Annotation(shape: .highlighter(from: CGPoint(x: 0, y: 0), to: CGPoint(x: 10, y: 0))),
      Annotation(
        shape: .text("注意这里 · emoji 🐱", origin: CGPoint(x: 7, y: 8)),
        style: Annotation.Style(color: .blue, weight: .large, option: 2)),
      Annotation(shape: .counter(3, center: CGPoint(x: 12, y: 13))),
      Annotation(shape: .mosaic(CGRect(x: 2, y: 2, width: 20, height: 20))),
      Annotation(shape: .spotlight(CGRect(x: 4, y: 4, width: 44, height: 44))),
    ]
    #expect(all.count == Annotation.Tool.allCases.count)
    let json = try #require(ShotHistory.encode(all))
    #expect(ShotHistory.decode(json) == all)
    // 空的不占地方；读不懂的不崩
    #expect(ShotHistory.encode([]) == nil)
    #expect(ShotHistory.decode("{坏掉的") == nil)
  }

  /// 记一条：图和缩略图写在自己的目录里，读回来是同一条；改标注、记存到哪、钉过都落库
  @Test func recordsAndUpdates() async throws {
    let (history, root) = try makeHistory()
    defer { try? FileManager.default.removeItem(at: root) }
    let id = try #require(
      await history.record(image(), scale: 2, source: "Safari"))
    #expect(history.items.count == 1)
    let item = try #require(history.items.first)
    #expect(item.kind == .shot && item.source == "Safari" && item.scale == 2)
    #expect(item.pixelSize == CGSize(width: 400, height: 300))
    #expect(item.bytes > 0 && item.annotations.isEmpty && item.pinnedAt == nil)
    #expect(FileManager.default.fileExists(atPath: history.url(for: id).path))
    #expect(FileManager.default.fileExists(atPath: history.thumbnailURL(for: id).path))
    #expect(await history.image(for: id)?.width == 400)
    #expect(history.item(id)?.source == "Safari")
    let drawn = [Annotation(shape: .rectangle(CGRect(x: 1, y: 2, width: 3, height: 4)))]
    try await update(history, id, drawn)
    #expect(history.items.first?.annotations == drawn)
    history.markSaved(id, to: URL(filePath: "/tmp/a.png"))
    history.markPinned(id)
    #expect(history.items.first?.savedPath == "/tmp/a.png")
    #expect(history.items.first?.pinnedAt != nil)
  }

  /// 删一条连图一起删；清空之后目录里什么都不剩
  @Test func removesFiles() async throws {
    let (history, root) = try makeHistory()
    defer { try? FileManager.default.removeItem(at: root) }
    let id = try #require(await history.record(image(), scale: 2))
    var removed: [UUID] = []
    history.onRemoved = { removed += $0 }
    history.remove([id])
    #expect(history.items.isEmpty && history.item(id) == nil)
    #expect(removed == [id])
    // 文件在主线程外删
    func gone(_ id: UUID) -> Bool {
      !FileManager.default.fileExists(atPath: history.url(for: id).path)
        && !FileManager.default.fileExists(atPath: history.thumbnailURL(for: id).path)
    }
    try await waitUntil { gone(id) }
    #expect(gone(id))
    let a = try #require(await history.record(image(), scale: 2))
    let b = try #require(await history.record(image(), scale: 2))
    history.clear()
    #expect(history.items.isEmpty)
    try await waitUntil { gone(a) && gone(b) }
    #expect(gone(a) && gone(b))
  }

  /// 目录里没有记录的图启动时清掉；有记录的、刚写的、别的名字的不动（对标排查 screenshot-A3）
  @Test func orphanFilesAreRemoved() async throws {
    let folder = URL.temporaryDirectory.appending(path: "shots-\(UUID().uuidString)")
    try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
    defer { try? FileManager.default.removeItem(at: folder) }
    let (kept, lost, fresh) = (UUID().uuidString, UUID().uuidString, UUID().uuidString)
    let old = [FileAttributeKey.creationDate: Date.now.addingTimeInterval(-3600)]
    for name in ["\(kept).png", "\(kept)-t.png", "\(lost).png", "\(lost)-t.png", "笔记.png"] {
      let path = folder.appending(path: name).path
      FileManager.default.createFile(atPath: path, contents: Data([1]), attributes: old)
    }
    try Data([1]).write(to: folder.appending(path: "\(fresh).png"))
    await ShotHistory.removeOrphans(
      in: folder, keeping: [kept], createdBefore: Date.now.addingTimeInterval(-60))
    #expect(
      try Set(FileManager.default.contentsOfDirectory(atPath: folder.path))
        == ["\(kept).png", "\(kept)-t.png", "\(fresh).png", "笔记.png"])
  }

  /// 删了的重开库也不回来（一次删几条）
  @Test func removalSurvivesReopen() async throws {
    let (history, root) = try makeHistory()
    defer { try? FileManager.default.removeItem(at: root) }
    var ids: [UUID] = []
    for _ in 0..<3 { ids.append(try #require(await history.record(image(), scale: 2))) }
    history.remove([ids[0], ids[2]])
    let reopened = try ShotHistory(
      db: Database(path: root.appending(path: "test.sqlite").path),
      directory: root.appending(path: "shots"))
    #expect(reopened.items.map(\.id) == [ids[1]])
  }

  /// 录屏 / 录音：只记文件路径和封面（拍板 B1）
  @Test func recordsFiles() async throws {
    let (history, root) = try makeHistory()
    defer { try? FileManager.default.removeItem(at: root) }
    let file = URL(filePath: "/tmp/kitty-test.mp4")
    let id = try #require(
      await history.record(file: file, poster: image(), kind: .video))
    let item = try #require(history.items.first)
    #expect(item.kind == .video && item.filePath == file.path && item.id == id)
    #expect(await history.thumbnail(for: id) != nil)
  }

  /// 「保留截图历史」关掉之后不再记，已经记下的留着（拍板 B3）
  @Test func offKeepsWhatIsThere() async throws {
    let (history, root) = try makeHistory()
    defer { try? FileManager.default.removeItem(at: root) }
    _ = await history.record(image(), scale: 2)
    history.defaults.set(false, forKey: Prefs.shotHistory)
    #expect(!history.isOn)
    #expect(await history.record(image(), scale: 2) == nil)
    #expect(history.items.count == 1)
  }

  // MARK: 图里的字（第七轮体检 N2）

  /// 一次只识一条、新的在前；还有没识的才调 more；录制的不识；识出来的写进库（重开还在），图里没字记成 ""
  @Test func readsTextOneAtATime() async throws {
    let (history, root) = try makeHistory()
    defer { try? FileManager.default.removeItem(at: root) }
    var pending = 0
    history.onTextPending = { pending += 1 }
    let older = try #require(await history.record(image(), scale: 2))
    let video = try #require(
      await history.record(
        file: URL(filePath: "/tmp/kitty-test.mov"), poster: image(), kind: .video))
    let newer = try #require(await history.record(image(), scale: 2, kind: .scroll))
    #expect(pending == 2)  // 录屏那条不排
    var asked: [URL] = []
    var more = 0
    func read(_ answer: String?, into id: UUID) async throws {
      history.readNextText(
        more: { more += 1 },
        recognize: { url in
          asked.append(url)
          return answer
        })
      try await waitUntil { history.item(id)?.text != nil }
    }
    try await read("Invoice 2026\n合计 ¥128", into: newer)
    #expect(asked == [history.url(for: newer)])
    #expect(history.item(newer)?.text == "Invoice 2026\n合计 ¥128")
    #expect(more == 1)
    try await read("", into: older)
    #expect(asked.last == history.url(for: older))
    #expect(history.item(older)?.text == "")
    #expect(more == 1)  // 识完了：不再排
    // 都识过了（录制的不算）：不再问
    history.readNextText(recognize: { url in
      asked.append(url)
      return "x"
    })
    try await Task.sleep(for: .milliseconds(100))
    #expect(asked.count == 2)
    #expect(history.item(video)?.text == nil)
    let reopened = try ShotHistory(
      db: Database(path: root.appending(path: "test.sqlite").path),
      directory: root.appending(path: "shots"))
    #expect(reopened.item(newer)?.text == "Invoice 2026\n合计 ¥128")
    #expect(reopened.item(older)?.text == "")
    #expect(reopened.item(video)?.text == nil)
  }

  /// 识不成的这次运行不再试（换下一条）；历史关着时不识
  @Test func failedOrOffSkipsText() async throws {
    let (history, root) = try makeHistory()
    defer { try? FileManager.default.removeItem(at: root) }
    let first = try #require(await history.record(image(), scale: 2))
    let second = try #require(await history.record(image(), scale: 2))
    var asked: [URL] = []
    var more = 0
    history.readNextText(
      more: { more += 1 },
      recognize: { url in
        asked.append(url)
        return nil
      })
    try await waitUntil { more == 1 }  // 没识成、还有一条没识：排下一轮
    #expect(history.item(second)?.text == nil)
    history.readNextText(recognize: { url in
      asked.append(url)
      return "ok"
    })
    try await waitUntil { history.item(first)?.text != nil }
    #expect(asked == [history.url(for: second), history.url(for: first)])
    _ = try #require(await history.record(image(), scale: 2))
    history.defaults.set(false, forKey: Prefs.shotHistory)
    history.readNextText(recognize: { url in
      asked.append(url)
      return "no"
    })
    try await Task.sleep(for: .milliseconds(100))
    #expect(asked.count == 2)
  }

  /// 原图换过（裁过、打了码）：认出来的字作废、排着重识（码底下、裁掉的字别还搜得到）；识的这一会儿原图换了，这次的结果不要
  @Test func newOriginalForgetsText() async throws {
    let (history, root) = try makeHistory()
    defer { try? FileManager.default.removeItem(at: root) }
    let original = pattern()
    let id = try #require(await history.record(original, composed: original, scale: 2))
    history.readNextText(recognize: { _ in "secret 123" })
    try await waitUntil { history.item(id)?.text != nil }
    var pending = 0
    history.onTextPending = { pending += 1 }
    let cut = try #require(original.cropping(to: CGRect(x: 40, y: 30, width: 200, height: 120)))
    history.update(id, annotations: [], composed: cut, original: cut, cropped: true)
    try await waitForEdit(history, id)
    #expect(history.item(id)?.text == nil)
    #expect(pending == 1)
    // 打码：识到一半时原图被换掉，读回来的那份不落
    var release: CheckedContinuation<Void, Never>?
    history.readNextText(recognize: { _ in
      await withCheckedContinuation { release = $0 }
      return "secret 123"
    })
    try await waitUntil { release != nil }
    let mosaic = Annotation(shape: .mosaic(CGRect(x: 10, y: 10, width: 40, height: 30)))
    history.update(
      id, annotations: [mosaic],
      composed: ShotHistory.compose(cut, annotations: [mosaic], scale: 2),
      original: cut)
    try await waitForEdit(history, id)
    release?.resume()
    try await Task.sleep(for: .milliseconds(100))
    #expect(history.item(id)?.text == nil)
    let reopened = try ShotHistory(
      db: Database(path: root.appending(path: "test.sqlite").path),
      directory: root.appending(path: "shots"))
    #expect(reopened.item(id)?.text == nil)
  }

  /// 打码写完原图以后、落标注之前又改了一回（评审：原来这时提前 return，既不作废也不加版本——盘上已经打码，库里还是旧图的字）：
  /// 写完原图那一下就作废。图做大一点，让缩略图那一步慢些，盯着原图文件换掉的那一刻插进第二次改动
  @Test func rewrittenOriginalForgetsTextEvenIfSuperseded() async throws {
    let (history, root) = try makeHistory()
    defer { try? FileManager.default.removeItem(at: root) }
    let big = image(width: 4000, height: 3000)
    let id = try #require(await history.record(big, composed: big, scale: 2))
    history.readNextText(recognize: { _ in "secret 123" })
    try await waitUntil { history.item(id)?.text != nil }
    func inode() -> Int? {
      (try? FileManager.default.attributesOfItem(atPath: history.url(for: id).path))?[
        .systemFileNumber] as? Int
    }
    let before = inode()
    let mosaic = Annotation(shape: .mosaic(CGRect(x: 10, y: 10, width: 400, height: 300)))
    history.update(
      id, annotations: [mosaic],
      composed: ShotHistory.compose(big, annotations: [mosaic], scale: 2),
      original: big)
    for _ in 0..<5000 where inode() == before {
      try await Task.sleep(for: .milliseconds(2))
    }
    #expect(inode() != before, "原图 10 秒还没换")
    // 第二次改动（不带马赛克）：第一次的缩略图做完时已经不是最后一次，落标注那一步不做了
    let arrow = Annotation(shape: .arrow(from: CGPoint(x: 10, y: 10), to: CGPoint(x: 80, y: 40)))
    history.update(id, annotations: [arrow], composed: big)
    try await waitForEdit(history, id)
    try await Task.sleep(for: .milliseconds(300))  // 第一次那一轮的尾巴
    #expect(history.item(id)?.text == nil)
    let reopened = try ShotHistory(
      db: Database(path: root.appending(path: "test.sqlite").path),
      directory: root.appending(path: "shots"))
    #expect(reopened.item(id)?.text == nil)
  }

  /// 旧库（没有 ocr_text 这一列）打开时补上，旧的条目照读、字是 nil（等着补）
  @Test func addsTextColumnToOldLibrary() throws {
    let root = FileManager.default.temporaryDirectory.appending(
      path: "kitty-shots-\(UUID().uuidString)")
    defer { try? FileManager.default.removeItem(at: root) }
    try FileManager.default.createDirectory(at: root, withIntermediateDirectories: true)
    let path = root.appending(path: "old.sqlite").path
    let old = try Database(path: path)
    try old.execute(
      """
      CREATE TABLE shots(id TEXT PRIMARY KEY, kind TEXT NOT NULL, created_at REAL NOT NULL,
        pixel_width INTEGER NOT NULL, pixel_height INTEGER NOT NULL, scale REAL NOT NULL,
        source_name TEXT, saved_path TEXT, file_path TEXT, annotations TEXT, pinned_at REAL,
        bytes INTEGER NOT NULL DEFAULT 0, frame TEXT, window INTEGER)
      """)
    let id = UUID()
    try old.execute(
      "INSERT INTO shots(id, kind, created_at, pixel_width, pixel_height, scale) VALUES(?, ?, ?, 4, 3, 2)",
      [id.uuidString, "shot", Date.now.timeIntervalSinceReferenceDate])
    let history = try ShotHistory(
      db: Database(path: path), directory: root.appending(path: "shots"))
    #expect(history.item(id) != nil)
    #expect(history.item(id)?.text == nil)
    let columns = try Database(path: path).query("PRAGMA table_info(shots)") { $0.text(1) }
    #expect(columns.contains("ocr_text"))
  }

  /// 搜图里的字（N2）：不分大小写、全半角；只命中来源的不露摘录，命中字的露从命中处前面几个字起的一段
  @Test func searchesTextInImages() {
    var invoice = item(.shot, 0, source: "Safari")
    invoice.text = "Order summary\nInvoice No. 2026-118\n合计 ¥128"
    var empty = item(.scroll, 0, source: "Chrome")
    empty.text = ""
    let video = item(.video, 0, source: "Invoice Maker")
    let items = [invoice, empty, video]
    func shown(_ search: String) -> [UUID] {
      ShotHistoryModel.filtered(items, search: search, filter: .all).map(\.id)
    }
    #expect(shown("invoice") == [invoice.id, video.id])  // 一条命中字、一条命中来源
    #expect(shown("ＩＮＶＯＩＣＥ") == [invoice.id])  // 全角也认（来源那条是半角比的，不认）
    #expect(shown("合计") == [invoice.id])
    #expect(shown("nothing") == [])
    // 按空白切词、每个词都要命中（评审）：跨行的两个词、落在不同字段（来源 + 图里的字）的两个词都找得到；有一个词哪儿都没有就不算
    #expect(shown("summary invoice") == [invoice.id])  // 识出来的字里这两个词隔着换行
    #expect(shown("safari 合计") == [invoice.id])
    #expect(shown("invoice maker") == [video.id])
    #expect(shown("invoice nothing") == [])
    // 摘录：拉丁文字从词首开始（不是「…mmary Invoice」）；几个词时从第一个命中的词附近
    #expect(
      ShotHistoryModel.textExcerpt(invoice.text, search: "invoice")
        == "…summary Invoice No. 2026-118 合计 ¥128")
    #expect(
      ShotHistoryModel.textExcerpt(invoice.text, search: "safari 合计")
        == "…2026-118 合计 ¥128")
    #expect(
      ShotHistoryModel.textExcerpt(invoice.text, search: "合计 invoice")
        == "…summary Invoice No. 2026-118 合计 ¥128")
    // 前面是个很长的词：退不到词首就往后挪到下一个词
    #expect(
      ShotHistoryModel.textExcerpt("Supercalifragilisticexpialidocious invoice", search: "invoice")
        == "…invoice")
    #expect(
      ShotHistoryModel.textExcerpt(invoice.text, search: "order")
        == invoice.text.map {
          $0.replacingOccurrences(of: "\n", with: " ")
        })
    #expect(ShotHistoryModel.textExcerpt(invoice.text, search: "safari") == nil)  // 只命中来源
    #expect(ShotHistoryModel.textExcerpt(invoice.text, search: "  ") == nil)
    #expect(ShotHistoryModel.textExcerpt(nil, search: "invoice") == nil)
  }

  // MARK: 历史窗口（第 2 批）

  private func item(
    _ kind: ShotHistory.Kind, _ daysAgo: Double, source: String? = nil, now: Date = .now
  ) -> ShotHistory.Item {
    ShotHistory.Item(
      id: UUID(), kind: kind, createdAt: now.addingTimeInterval(-daysAgo * 86400),
      pixelSize: CGSize(width: 1200, height: 800), scale: 2, source: source)
  }

  /// 筛选和搜索：按种类分「全部 / 截图 / 长截图 / 录制」，搜的是来源和种类
  @Test func filtersAndSearches() {
    let items = [
      item(.shot, 0, source: "Safari"), item(.scroll, 0, source: "Chrome"),
      item(.video, 0, source: "Xcode"), item(.audio, 0), item(.gif, 0),
    ]
    func shown(_ filter: ShotHistoryModel.Filter, _ search: String = "") -> Int {
      ShotHistoryModel.filtered(items, search: search, filter: filter).count
    }
    #expect(shown(.all) == 5)
    #expect(shown(.shot) == 1)
    #expect(shown(.scroll) == 1)
    #expect(shown(.recording) == 3)  // 录屏 + 录音 + GIF
    #expect(shown(.all, "safari") == 1)  // 不分大小写
    #expect(shown(.all, "长截图") == 1)  // 种类名也搜得到
    #expect(shown(.recording, "safari") == 0)  // 筛选和搜索一起生效
    #expect(shown(.all, "  ") == 5)  // 只有空格不算搜
  }

  /// 按天分组：今天、昨天写成字，更早的写日期；每组内部新的在前
  @Test func groupsByDay() throws {
    let now = Date(timeIntervalSinceReferenceDate: 800_000_000)
    let today = [item(.shot, 0, now: now), item(.shot, 0.2, now: now)]
    let groups = ShotHistoryModel.group(today + [item(.shot, 1, now: now)], now: now)
    #expect(groups.count == 2)
    #expect(groups.first?.title == "今天" && groups.first?.items.count == 2)
    #expect(groups.first?.items.first?.id == today[0].id)  // 新的在前
    #expect(groups.last?.title == "昨天")
    #expect(ShotHistoryModel.group([], now: now).isEmpty)
    // 更早的写日期、不带时间（原来会跟出个 0:00）；写法跟系统语言走，这里只锁「没有时间」
    let older = ShotHistoryModel.group([item(.shot, 9, now: now)], now: now)
    let title = try #require(older.first?.title)
    #expect(!title.isEmpty && !title.contains(":") && title != "今天" && title != "昨天")
  }

  /// 分组记了一份（P2）：历史变了、搜索词 / 筛选换了都跟着重算，没变时给的是同一份
  @Test func groupsFollowChanges() throws {
    let (history, root) = try makeHistory()
    defer { try? FileManager.default.removeItem(at: root) }
    let items = [item(.shot, 0, source: "Safari"), item(.video, 1, source: "Xcode")]
    history.seed(items)
    let model = ShotHistoryModel(history: history)
    #expect(model.groups.flatMap(\.items).map(\.id) == items.map(\.id))
    model.search = "xcode"
    #expect(model.shown.map(\.id) == [items[1].id])
    model.search = ""
    model.filter = .shot
    #expect(model.shown.map(\.id) == [items[0].id])
    model.filter = .all
    var saved = items[0]
    saved.savedPath = "/tmp/存过.png"
    history.seed([saved, items[1]])
    #expect(model.groups.first?.items.first?.savedPath == "/tmp/存过.png")
    history.remove([items[1].id])
    #expect(model.shown.map(\.id) == [items[0].id])
  }

  /// 删了能放回来（2026-12-30）：记录、标注、图里的字、顺序都和删之前一样，图还在；真删（清空、过一会儿）以后就放不回来了
  @Test func undoesDeletion() async throws {
    let (history, root) = try makeHistory()
    defer { try? FileManager.default.removeItem(at: root) }
    let mark = Annotation(shape: .rectangle(CGRect(x: 1, y: 1, width: 9, height: 9)))
    var ids: [UUID] = []
    for source in ["Safari", "Xcode", "Mail"] {
      ids.append(
        try #require(
          await history.record(image(), scale: 2, annotations: [mark], source: source)))
    }
    history.readNextText {
    } recognize: { _ in
      "发票"
    }
    try await waitUntil { history.items[0].text != nil }
    let before = history.items
    let model = ShotHistoryModel(history: history)
    var counts: [Int] = []
    model.actions.deleted = { counts.append($0) }
    #expect(!model.undoDelete(), "没删过")

    model.picked = [ids[0], ids[2]]
    model.deleteSelection()
    #expect(history.items.map(\.id) == [ids[1]] && counts == [2])
    #expect(model.undoDelete())
    #expect(history.items == before && model.picked == [ids[0], ids[2]])
    #expect(FileManager.default.fileExists(atPath: history.url(for: ids[0]).path))
    // 库里也回来了，不只是内存里
    let again = try ShotHistory(
      db: Database(path: root.appending(path: "test.sqlite").path),
      directory: root.appending(path: "shots"))
    #expect(again.items == before)

    // 一批一批往回放：后删的先回来
    model.delete([ids[0]])
    model.delete([ids[1]])
    #expect(model.undoDelete() && model.picked == [ids[1]])
    history.forgetRemoved()
    #expect(!model.undoDelete())
    try await waitUntil { !FileManager.default.fileExists(atPath: history.url(for: ids[0]).path) }
    #expect(!FileManager.default.fileExists(atPath: history.url(for: ids[0]).path))
    #expect(!FileManager.default.fileExists(atPath: history.thumbnailURL(for: ids[0]).path))

    // 清空连刚删的一起真删
    model.delete([ids[1]])
    model.clear()
    #expect(!model.undoDelete() && history.items.isEmpty)
    try await waitUntil { !FileManager.default.fileExists(atPath: history.url(for: ids[1]).path) }
    #expect(!FileManager.default.fileExists(atPath: history.url(for: ids[1]).path))
  }

  /// 网格底下「清空历史…」（issue #62）：不看搜索和筛选，整个历史清掉、选中跟着清；左边那句的天数照设置
  @Test func clearsWholeHistory() throws {
    let (history, root) = try makeHistory()
    defer { try? FileManager.default.removeItem(at: root) }
    let items = [item(.shot, 0, source: "Safari"), item(.video, 1, source: "Xcode")]
    history.seed(items)
    let model = ShotHistoryModel(history: history)
    model.filter = .shot
    model.selection = items[0].id
    model.clear()
    #expect(history.items.isEmpty && model.picked.isEmpty && model.anchor == nil)
    #expect(ShotHistoryView.countLine(count: 2, days: 30) == "共 2 条 · 保留 30 天")
    #expect(ShotHistoryView.countLine(count: 2, days: 0) == "共 2 条 · 一直留着")
  }

  /// 说明那两行：时间 · 尺寸 · 来源；第二行写存到哪、几条标注、钉过没有
  @Test func captions() {
    var shot = item(.shot, 0, source: "Safari")
    #expect(ShotHistoryModel.caption(shot).contains("1200 × 800"))
    #expect(ShotHistoryModel.caption(shot).hasSuffix("Safari"))
    #expect(ShotHistoryModel.details(shot).isEmpty)
    shot.savedPath = "/tmp/a.png"
    shot.annotations = [Annotation(shape: .rectangle(CGRect(x: 0, y: 0, width: 2, height: 2)))]
    shot.pinnedAt = .now
    let details = ShotHistoryModel.details(shot)
    #expect(details.contains("1 条标注") && details.contains("钉过") && details.contains("已存到"))
  }

  /// 成品图：没标注就是原图本身，有标注才合成一张新的（拍板 A1、C2）
  @Test func composesOnlyWithAnnotations() async throws {
    let (history, root) = try makeHistory()
    defer { try? FileManager.default.removeItem(at: root) }
    let id = try #require(await history.record(image(), scale: 2))
    let plain = try #require(history.items.first)
    let original = try #require(await history.composed(plain))
    #expect(original.width == 400)
    try await update(
      history, id, [Annotation(shape: .rectangle(CGRect(x: 1, y: 1, width: 9, height: 9)))])
    let drawn = try #require(history.items.first)
    let composed = try #require(await history.composed(drawn))
    #expect(composed.width == 400 && composed.height == 300)
  }

  /// 拷贝 / 存储编好的那份 PNG 直接当原图（R6：不再编第二遍），成品图给了就照它缩缩略图（不再合成）
  @Test func recordsWithTheSharedPNG() async throws {
    let (history, root) = try makeHistory()
    defer { try? FileManager.default.removeItem(at: root) }
    let original = image()
    let png = try #require(await ScreenshotOutput.png(original, scale: 2))
    // 成品给一张不一样的（全红）：缩略图该照它，不是照原图
    let red = image(tint: CGColor(red: 1, green: 0, blue: 0, alpha: 1))
    let id = try #require(
      await history.record(original, png: png, composed: red, scale: 2))
    #expect(try Data(contentsOf: history.url(for: id)) == png)
    let thumbnail = try #require(await history.thumbnail(for: id))
    #expect(Self.redness(of: thumbnail) > 0.9, "缩略图没照给的成品图缩")
  }

  /// 标注没变就不重做缩略图（R6：原来每次出图都在主线程上读原图重合成）
  @Test func updateWithSameAnnotationsDoesNothing() async throws {
    let (history, root) = try makeHistory()
    defer { try? FileManager.default.removeItem(at: root) }
    let drawn = [Annotation(shape: .rectangle(CGRect(x: 1, y: 1, width: 9, height: 9)))]
    let id = try #require(await history.record(image(), scale: 2, annotations: drawn))
    var redrawn = 0
    history.onThumbnailChanged = { _ in redrawn += 1 }
    history.update(id, annotations: drawn, composed: image())
    try await Task.sleep(for: .milliseconds(200))
    #expect(redrawn == 0)
  }

  /// 缩略图还在重做时整条删了：不留孤儿缩略图（B9）。删文件是在主线程外做的：全量并行跑、线程池被别的测试占满时，
  /// 400 ms 里不一定删完（第三轮体检第 5 批全量时偶发落空过）——先按轮数等它删掉（最多约 5 秒），再等 400 ms 看重做的
  /// 那一下没把它写回来
  @Test func updateThenRemoveLeavesNoThumbnail() async throws {
    let (history, root) = try makeHistory()
    defer { try? FileManager.default.removeItem(at: root) }
    let id = try #require(await history.record(image(), scale: 2))
    let big = image(width: 3000, height: 3000)
    history.update(
      id, annotations: [Annotation(shape: .rectangle(CGRect(x: 1, y: 1, width: 9, height: 9)))],
      composed: big)
    history.remove([id])
    let path = history.thumbnailURL(for: id).path
    for _ in 0..<200 where FileManager.default.fileExists(atPath: path) {
      try await Task.sleep(for: .milliseconds(25))
    }
    try await Task.sleep(for: .milliseconds(400))
    #expect(!FileManager.default.fileExists(atPath: path))
  }

  /// 改完标注之后缩略图跟着重做（2026-10-26 手测：历史里看着像没改过）
  @Test func updateRedrawsThumbnail() async throws {
    let (history, root) = try makeHistory()
    defer { try? FileManager.default.removeItem(at: root) }
    let id = try #require(await history.record(image(), scale: 2))
    let before = try Data(contentsOf: history.thumbnailURL(for: id))
    var redrawn: UUID?
    history.onThumbnailChanged = { redrawn = $0 }
    try await update(
      history, id,
      [
        Annotation(
          shape: .rectangle(CGRect(x: 10, y: 10, width: 120, height: 80)),
          style: Annotation.Style(color: .red, weight: .large))
      ])
    // 重做是异步的：等它写完
    for _ in 0..<40 where redrawn == nil {
      try await Task.sleep(for: .milliseconds(25))
    }
    #expect(redrawn == id)
    let after = try Data(contentsOf: history.thumbnailURL(for: id))
    #expect(after != before, "缩略图没跟着标注变")
  }

  /// 记一条时缩略图画的就是成品：框选里画过标注的，历史里一眼就看得见
  @Test func thumbnailShowsAnnotations() async throws {
    let (history, root) = try makeHistory()
    defer { try? FileManager.default.removeItem(at: root) }
    let plain = try #require(await history.record(image(), scale: 2))
    let drawn = try #require(
      await history.record(
        image(), scale: 2,
        annotations: [
          Annotation(
            shape: .rectangle(CGRect(x: 10, y: 10, width: 120, height: 80)),
            style: Annotation.Style(color: .red, weight: .large))
        ]))
    let a = try Data(contentsOf: history.thumbnailURL(for: plain))
    let b = try Data(contentsOf: history.thumbnailURL(for: drawn))
    #expect(a != b)
    // 原图那份不带标注（回头还能接着改）
    #expect(
      try Data(contentsOf: history.url(for: plain)) == Data(contentsOf: history.url(for: drawn)))
  }

  /// 改完标注，**左边那片网格**里那张卡也跟着变（2026-10-26 用户手测：右边的预览变了、左边的列表没变）。
  /// 上面两个测只管到磁盘和缓存——缓存失效了和 SwiftUI 重不重画是两回事，所以这里把整扇窗摆到屏幕外
  /// 渲染出来、只比左边网格那一块的像素
  @Test func gridRedrawsAfterUpdate() async throws {
    let (history, root) = try makeHistory()
    defer { try? FileManager.default.removeItem(at: root) }
    let id = try #require(await history.record(image(width: 800, height: 600), scale: 2))
    ShotThumbnails.shared.clear()
    let model = ShotHistoryModel(history: history)
    var redrawn: UUID?
    history.onThumbnailChanged = { changed in  // 同 AppDelegate 的接法
      ShotThumbnails.shared.forget(changed)
      model.touch()
      redrawn = changed
    }
    let window = stage(ShotHistoryView(model: model))
    defer { window.orderOut(nil) }
    let settle = { for _ in 0..<4 { RunLoop.main.run(until: .now.addingTimeInterval(0.05)) } }
    settle()
    let content = try #require(window.contentView)
    // 左边网格那一块（卡片在左上角那一片；右边的预览不算）
    let grid = CGRect(x: 0, y: content.bounds.height - 320, width: 400, height: 300)
    func shot() throws -> Data {
      content.layoutSubtreeIfNeeded()
      let bitmap = try #require(content.bitmapImageRepForCachingDisplay(in: grid))
      content.cacheDisplay(in: grid, to: bitmap)
      return try #require(bitmap.representation(using: .png, properties: [:]))
    }
    let before = try shot()
    #expect(before.count > 2000, "网格那一块没画出东西，这个测就白跑了")
    try await update(
      history, id,
      [
        Annotation(
          shape: .rectangle(CGRect(x: 20, y: 20, width: 360, height: 260)),
          style: Annotation.Style(color: .red, weight: .large))
      ])
    for _ in 0..<40 where redrawn == nil {
      try await Task.sleep(for: .milliseconds(25))
    }
    #expect(redrawn == id)
    settle()
    #expect(try shot() != before, "改完标注，左边那张卡没跟着变")
  }

  /// 拖到别的 App 里去：没存过盘的拖一份**现合成**的成品 PNG（带标注，落到别人手上那一刻才写盘），
  /// 存过盘的就拖存的那个文件（名字是用户自己的）
  @Test func dragProvidesFile() async throws {
    let (history, root) = try makeHistory()
    defer { try? FileManager.default.removeItem(at: root) }
    let id = try #require(
      await history.record(
        image(), scale: 2,
        annotations: [
          Annotation(
            shape: .rectangle(CGRect(x: 10, y: 10, width: 120, height: 80)),
            style: Annotation.Style(color: .red, weight: .large))
        ]))
    let item = try #require(history.items.first { $0.id == id })
    let png = UTType.png.identifier
    let provider = history.dragProvider(for: item)
    #expect(provider.registeredTypeIdentifiers.contains(png))
    // 真的去拿一次（这一下才会合成 + 写盘）
    let data: Data = try await withCheckedThrowingContinuation { continuation in
      provider.loadFileRepresentation(forTypeIdentifier: png) { url, error in
        if let url {
          continuation.resume(returning: (try? Data(contentsOf: url)) ?? Data())
        } else {
          continuation.resume(throwing: error ?? CocoaError(.fileNoSuchFile))
        }
      }
    }
    #expect(data.prefix(4) == Data([0x89, 0x50, 0x4E, 0x47]), "拿到的不是 PNG")
    #expect(try data != Data(contentsOf: history.url(for: id)), "拖出去的那份要带标注，不是原图")

    // 存过盘之后：名字借存的那个文件的（内容照旧是历史里的成品，见 dragFollowsAnnotations）
    let saved = root.appending(path: "我自己命的名.png")
    try data.write(to: saved)
    history.markSaved(id, to: saved)
    let after = try #require(history.items.first { $0.id == id })
    #expect(history.dragProvider(for: after).suggestedName == "我自己命的名.png")
  }

  /// 改完标注拖出去的是新的那张（第三轮体检 R2）：存过盘的也不拖存的那个旧文件，拖历史里的原图 + 现在的标注；
  /// 旧的那份不再给（文件留着：拖进聊天的附件可能还在读，启动时整个目录清空）
  @Test func dragFollowsAnnotations() async throws {
    let (history, root) = try makeHistory()
    defer { try? FileManager.default.removeItem(at: root) }
    let id = try #require(await history.record(image(), scale: 2))
    let saved = root.appending(path: "我存过的.png")
    try Data(contentsOf: history.url(for: id)).write(to: saved)
    history.markSaved(id, to: saved)
    let (first, plain) = try await dragged(history, id)
    #expect(ShotHistory.isDisposable(first) && first.path != saved.path)
    #expect(first.lastPathComponent == "我存过的.png")  // 名字借存的那个
    #expect(Self.redness(of: plain) < 0.1)
    // 盖一块整张大的实心红矩形（option 1 = 实心），改完再拖
    try await update(
      history, id,
      [
        Annotation(
          shape: .rectangle(CGRect(x: 0, y: 0, width: 200, height: 150)),
          style: Annotation.Style(color: .red, weight: .large, option: 1))
      ])
    #expect(history.dragFileNow(for: try #require(history.item(id))) == nil)  // 旧的不再给
    let (second, drawn) = try await dragged(history, id)
    #expect(second != first && ShotHistory.isDisposable(second))
    #expect(FileManager.default.fileExists(atPath: first.path))  // 旧的那份不删
    #expect(Self.redness(of: drawn) > Self.redness(of: plain) + 0.1, "拖出去的还是旧图")
    // 存的那个文件不动
    #expect(FileManager.default.fileExists(atPath: saved.path))
    for made in [first, second] {
      try? FileManager.default.removeItem(at: made.deletingLastPathComponent())
    }
  }

  /// 多选一起拖（2026-10-29 用户报「选了几张，拖出去只拖走一张」）：按住的是选中的之一就拖全部选中的，选区外的只拖它；
  /// 没画标注的当场给文件（克隆原图），有标注的给文件承诺，放下时才合成、写到对方给的位置；录制的文件不在了不拖
  @Test func dragsTheWholeSelection() async throws {
    let (history, root) = try makeHistory()
    defer { try? FileManager.default.removeItem(at: root) }
    let red = Annotation(
      shape: .rectangle(CGRect(x: 0, y: 0, width: 200, height: 150)),
      style: Annotation.Style(color: .red, weight: .large, option: 1))
    let plain = try #require(await history.record(image(), scale: 2))
    let drawn = try #require(await history.record(image(), scale: 2, annotations: [red]))
    let other = try #require(await history.record(image(), scale: 2))
    let gone = root.appending(path: "删掉了的录屏.mov")
    try Data("假的录像".utf8).write(to: gone)
    let video = try #require(await history.record(file: gone, poster: image(), kind: .video))
    try FileManager.default.removeItem(at: gone)

    let items = history.items
    func item(_ id: UUID) -> ShotHistory.Item { items.first { $0.id == id }! }
    let model = ShotHistoryModel(history: history)
    model.click(plain, flags: [])
    model.click(drawn, flags: .command)
    #expect(Set(model.dragged(from: item(drawn)).map(\.id)) == [plain, drawn])
    #expect(model.dragged(from: item(other)).map(\.id) == [other])

    let file = try #require(history.dragWriter(for: item(plain)) as? NSURL)
    #expect(ShotHistory.isDisposable(file as URL))
    #expect(try Data(contentsOf: file as URL) == Data(contentsOf: history.url(for: plain)))
    #expect(history.dragWriter(for: item(video)) == nil)

    let promise = try #require(history.dragWriter(for: item(drawn)) as? NSFilePromiseProvider)
    let delegate = try #require(promise.delegate)
    #expect(
      delegate.filePromiseProvider(promise, fileNameForType: UTType.png.identifier)
        .hasPrefix("截图 "))
    let target = root.appending(path: "放下的.png")
    let error: (any Error)? = await withCheckedContinuation { continuation in
      delegate.filePromiseProvider(promise, writePromiseTo: target) {
        continuation.resume(returning: $0)
      }
    }
    #expect(error == nil)
    let source = try #require(CGImageSourceCreateWithURL(target as CFURL, nil))
    let dropped = try #require(CGImageSourceCreateImageAtIndex(source, 0, nil))
    #expect(Self.redness(of: dropped) > 0.1, "放下的那份没带标注")  // 没画标注的灰图约等于 0
    for made in [file as URL, history.dragFileNow(for: item(drawn))].compactMap(\.self) {
      try? FileManager.default.removeItem(at: made.deletingLastPathComponent())
    }
  }

  /// 录制的拖的那一下才克隆一份（第三轮体检 R3：晾衣绳允许拖进废纸篓，扔掉的得是这份、不是用户的录像；
  /// 不先备着：克隆和原文件共用数据块，用户删了原录像空间回不来）
  @Test func dragClonesUserFiles() async throws {
    let (history, root) = try makeHistory()
    defer { try? FileManager.default.removeItem(at: root) }
    let file = root.appending(path: "录屏 2026-10-27.mov")
    try Data("假的录像".utf8).write(to: file)
    let id = try #require(await history.record(file: file, poster: image(), kind: .video))
    let item = try #require(history.item(id))
    let url = try #require(history.dragFileNow(for: item))  // 同步：晾衣绳在鼠标拖动里调
    #expect(url != file && ShotHistory.isDisposable(url))
    #expect(url.lastPathComponent == file.lastPathComponent)
    #expect(try Data(contentsOf: url) == Data(contentsOf: file))
    // 拖进废纸篓扔的是克隆：用户的文件还在
    try FileManager.default.removeItem(at: url)
    #expect(FileManager.default.fileExists(atPath: file.path))
    #expect(!ShotHistory.isDisposable(file))
    // 每拖一次现克隆一份（不记着），历史窗口那条路也一样
    let again = try #require(await history.dragFile(for: item))
    #expect(again != url && ShotHistory.isDisposable(again))
    // 删掉这一条：录制的原文件不动，拖出去的克隆也不删（启动时清空）
    history.remove([id])
    try await Task.sleep(for: .milliseconds(100))
    #expect(FileManager.default.fileExists(atPath: file.path))
    #expect(FileManager.default.fileExists(atPath: again.path))
    for made in [url, again] {
      try? FileManager.default.removeItem(at: made.deletingLastPathComponent())
    }
  }

  /// 缩略图缓存（P2）：读不到的记下、不再读盘；读的途中被 forget（改完标注）的那份不进缓存；
  /// keep(only:) 只留给的那几张。用自己的一份缓存（共用的那份别的测会清）
  @Test func thumbnailCache() async throws {
    let cache = ShotThumbnails()
    let tiny = image(width: 40, height: 30)
    let a = item(.shot, 0)
    let b = item(.shot, 0)
    var reads = 0
    // 读不到：记下，第二次不再读
    #expect(
      await cache.image(for: a) {
        reads += 1
        return nil
      } == nil)
    #expect(
      await cache.image(for: a) {
        reads += 1
        return tiny
      } == nil)
    #expect(reads == 1)
    // forget 之后重新读。「还在缓存里」不断言：系统内存紧时 NSCache 会整个清掉（全量并行跑时见过），只测清不清
    cache.forget(a.id)
    #expect(await cache.image(for: a) { tiny } != nil)
    // 读的途中 forget：读回来的照样给调用方，但不进缓存
    cache.forget(a.id)
    let (gate, open) = AsyncStream<Void>.makeStream()
    var begun = false
    let loading = Task {
      await cache.image(for: a) {
        begun = true
        for await _ in gate {}
        return tiny
      }
    }
    while !begun { await Task.yield() }
    cache.forget(a.id)
    open.finish()
    #expect(await loading.value != nil)
    #expect(cache.cached(a.id) == nil, "forget 之前开始读的那份进了缓存")
    // keep(only:)：只留给的那几张
    _ = await cache.image(for: a) { tiny }
    _ = await cache.image(for: b) { tiny }
    cache.keep(only: [b.id])
    #expect(cache.cached(a.id) == nil)
  }

  /// 摆一扇屏幕外的窗口（同全部便签窗口的那几扇：不激活、不会被 AppKit 拽回屏幕里）
  private func stage(_ view: some View) -> NSWindow {
    let window = Offscreen(contentViewController: .windowContent(view))
    window.styleMask = [.titled, .closable, .resizable, .fullSizeContentView]
    window.toolbarStyle = .unified
    window.isReleasedWhenClosed = false
    window.setContentSize(NSSize(width: 960, height: 620))
    window.setFrameOrigin(NSPoint(x: -20000, y: -20000))
    window.orderFront(nil)
    return window
  }

  /// 窗口里的快捷键真按一遍（屏幕外的窗口、不激活，事件直接交给 performKeyEquivalent）：
  /// 挂在看不见的按钮上的键最容易「挂上了却不灵」，光看代码看不出来
  @Test func shortcutsReachTheActions() async throws {
    let (history, root) = try makeHistory()
    defer { try? FileManager.default.removeItem(at: root) }
    var ids: [UUID] = []
    for _ in 0..<3 { ids.append(try #require(await history.record(image(), scale: 2))) }
    let model = ShotHistoryModel(history: history)
    var done: [String] = []
    model.actions.copy = { _ in done.append("拷贝") }
    model.actions.save = { _ in done.append("存储") }
    model.actions.saveAs = { _ in done.append("另存为") }
    model.actions.pin = { _ in done.append("钉图") }
    model.actions.recognize = { _ in done.append("识字") }
    model.actions.edit = { _ in done.append("改标注") }
    let window = stage(ShotHistoryView(model: model))
    defer { window.orderOut(nil) }
    #expect(window.screen == nil)  // 没被挪进屏幕里（跑测试时不闪窗口）
    let settle = { for _ in 0..<4 { RunLoop.main.run(until: .now.addingTimeInterval(0.05)) } }
    func press(
      _ characters: String, _ keyCode: Int, _ flags: NSEvent.ModifierFlags = .command,
      plain: String? = nil
    ) throws -> Bool {
      defer { settle() }
      return window.performKeyEquivalent(
        with: try #require(
          NSEvent.keyEvent(
            with: .keyDown, location: .zero, modifierFlags: flags, timestamp: 0,
            windowNumber: window.windowNumber, context: nil, characters: characters,
            charactersIgnoringModifiers: plain ?? characters, isARepeat: false,
            keyCode: UInt16(keyCode))))
    }
    func arrow(_ scalar: Int, _ keyCode: Int) throws -> Bool {
      let text = String(UnicodeScalar(UInt32(scalar))!)
      return try press(text, keyCode, [], plain: text)
    }
    settle()

    // 没选中的时候：⌘C 不接（那颗按钮是灰的），事件让给别人
    #expect(try !press("c", kVK_ANSI_C))
    #expect(done.isEmpty)

    // 方向键挑：最新的在最前
    #expect(try arrow(NSRightArrowFunctionKey, kVK_RightArrow))
    #expect(model.selection == ids[2])
    #expect(try arrow(NSRightArrowFunctionKey, kVK_RightArrow))
    #expect(model.selection == ids[1])
    // ↓ 跳一行（一行几张由窗口宽度量出来，少于一行时落到最后一张）
    let columns = model.columnsPerRow
    #expect(columns >= 1)
    #expect(try arrow(NSDownArrowFunctionKey, kVK_DownArrow))
    #expect(model.selection == ids[0])
    #expect(try arrow(NSUpArrowFunctionKey, kVK_UpArrow))
    #expect(model.selection == ids[min(2, columns)])
    #expect(try arrow(NSLeftArrowFunctionKey, kVK_LeftArrow))

    // 选中了：每个键落到对应的动作上
    model.selection = ids[1]
    settle()
    #expect(try press("c", kVK_ANSI_C))
    #expect(try press("s", kVK_ANSI_S))
    // ⇧⌘S 是窗口自己认的（本地按键监听在 performKeyEquivalent 之前，屏外发事件走不到那条路）
    #expect(
      ShotHistoryWindow.handlesKeyDown(
        try #require(
          NSEvent.keyEvent(
            with: .keyDown, location: .zero, modifierFlags: [.command, .shift], timestamp: 0,
            windowNumber: window.windowNumber, context: nil, characters: "S",
            charactersIgnoringModifiers: "S", isARepeat: false, keyCode: UInt16(kVK_ANSI_S))),
        in: window, model: model))
    // 钉图是单键 T（第五轮体检 U4③）；⌘P 不再接
    #expect(try !press("p", kVK_ANSI_P))
    #expect(try press("t", kVK_ANSI_T, []))
    #expect(try press("o", kVK_ANSI_O))
    #expect(try press("\r", kVK_Return, []))
    #expect(done == ["拷贝", "存储", "另存为", "钉图", "识字", "改标注"], "实际：\(done)")

    // ⌘A 全选，之后 ⌘C 走批量那条
    var copiedMany = 0
    model.actions.copyMany = { copiedMany = $0.count }
    #expect(try press("a", kVK_ANSI_A, plain: "a"))
    #expect(model.picked.count == 3)
    #expect(try press("c", kVK_ANSI_C))
    #expect(copiedMany == 3, "多选时 ⌘C 没走批量（实际 \(copiedMany)）")
    #expect(done.count == 6, "多选时不该再走单条那条（实际 \(done)）")

    // ⌘1…⌘4 换筛选
    #expect(try press("3", kVK_ANSI_3) && model.filter == .scroll)
    #expect(try press("1", kVK_ANSI_1) && model.filter == .all)
  }

  /// 方向键挑到看不见的那一行时，内容区跟着滚（2026-10-27 用户手测报的）。
  /// 真量滚动视图的位置：光看代码看不出 ScrollViewReader 接没接上
  @Test func arrowKeysScrollIntoView() async throws {
    let (history, root) = try makeHistory()
    defer { try? FileManager.default.removeItem(at: root) }
    // 够滚起来的条数（窗口 620 高，一行约 150）
    for _ in 0..<30 { _ = await history.record(image(width: 200, height: 150), scale: 2) }
    let model = ShotHistoryModel(history: history)
    let window = stage(ShotHistoryView(model: model))
    defer { window.orderOut(nil) }
    let settle = { for _ in 0..<4 { RunLoop.main.run(until: .now.addingTimeInterval(0.05)) } }
    settle()
    // 窗口里内容最高的那个滚动视图就是左边的网格
    func scrollViews(_ view: NSView) -> [NSScrollView] {
      (view as? NSScrollView).map { [$0] } ?? [] + view.subviews.flatMap(scrollViews)
    }
    let content = try #require(window.contentView)
    let grid = try #require(
      scrollViews(content).max {
        ($0.documentView?.frame.height ?? 0)
          < ($1.documentView?.frame.height ?? 0)
      })
    #expect(
      (grid.documentView?.frame.height ?? 0) > grid.contentSize.height + 50, "没撑出可滚的内容")
    let before = grid.documentVisibleRect.origin.y

    // 一路按 ↓ 到最后一张
    let down = String(UnicodeScalar(UInt32(NSDownArrowFunctionKey))!)
    for _ in 0..<12 {
      _ = window.performKeyEquivalent(
        with: try #require(
          NSEvent.keyEvent(
            with: .keyDown, location: .zero, modifierFlags: [], timestamp: 0,
            windowNumber: window.windowNumber, context: nil, characters: down,
            charactersIgnoringModifiers: down, isARepeat: false, keyCode: UInt16(kVK_DownArrow))))
      settle()
    }
    #expect(model.selection == history.items.last?.id, "没走到最后一张")
    #expect(grid.documentVisibleRect.origin.y != before, "选中挪到看不见的那行，内容区没跟着滚")
  }

  /// 多选（2026-10-27 用户要的）：⌘ 点加选 / 去掉、⇧ 点连一段、⌘A 全选、⇧ 方向键连着选；
  /// 批量动作拿到的是按列出来的顺序排好的那几条
  @Test func multiSelect() async throws {
    let (history, root) = try makeHistory()
    defer { try? FileManager.default.removeItem(at: root) }
    var ids: [UUID] = []
    for _ in 0..<5 { ids.append(try #require(await history.record(image(), scale: 2))) }
    let model = ShotHistoryModel(history: history)
    let order = model.shown.map(\.id)  // 最新的在前
    #expect(order == ids.reversed())

    model.click(order[0], flags: [])
    #expect(model.picked == [order[0]] && model.selection == order[0])
    // ⌘ 点：加进来，再点一下去掉
    model.click(order[2], flags: .command)
    #expect(model.picked == [order[0], order[2]])
    #expect(model.selection == nil, "选着两条时右边不该出单条的预览")
    model.click(order[2], flags: .command)
    #expect(model.picked == [order[0]])
    // ⇧ 点：从锚点连过去（往回点也一样）
    model.click(order[3], flags: .shift)
    // ⌘ 点过的 order[0] 不丢，⇧ 从锚点 order[2] 连到 order[3]（同访达）
    #expect(model.picked == [order[0], order[2], order[3]])
    model.click(order[4], flags: [])
    model.click(order[1], flags: .shift)
    #expect(model.picked == Set(order[1...4]))
    // ⌘A：只全选现在列出来的
    model.pickAll()
    #expect(model.picked.count == 5)
    model.filter = .scroll
    model.pickAll()
    #expect(model.picked.isEmpty, "筛掉的也被选上了")
    model.filter = .all
    // ⇧ 方向键：从锚点连着长
    model.click(order[0], flags: [])
    #expect(ShotHistoryWindow.arrowStep(UInt16(kVK_RightArrow), columns: 3) == 1)
    #expect(ShotHistoryWindow.arrowStep(UInt16(kVK_DownArrow), columns: 3) == 3)
    #expect(ShotHistoryWindow.arrowStep(UInt16(kVK_ANSI_A), columns: 3) == nil)
    model.move(by: 1, extend: true)
    model.move(by: 1, extend: true)
    #expect(model.picked == Set(order[0...2]))
    #expect(model.anchor == order[2])
    #expect(model.chosen.map(\.id) == Array(order[0...2]))
    // 不按 ⇧ 的方向键还是只选一张
    model.move(by: 1)
    #expect(model.picked == [order[3]])
    // 删掉的不留在选中里
    model.click(order[0], flags: [])
    model.click(order[2], flags: .shift)
    model.delete([order[1]])
    #expect(model.picked == [order[0], order[2]])
  }

  /// 两条之间那一段、多选时那一行说明（纯函数）
  @Test func spanAndSummary() {
    let ids = (0..<5).map { _ in UUID() }
    #expect(ShotHistoryModel.span(from: ids[1], to: ids[3], in: ids) == Array(ids[1...3]))
    #expect(ShotHistoryModel.span(from: ids[3], to: ids[1], in: ids) == Array(ids[1...3]))
    #expect(ShotHistoryModel.span(from: ids[2], to: ids[2], in: ids) == [ids[2]])
    #expect(ShotHistoryModel.span(from: UUID(), to: ids[1], in: ids) == nil)
    func made(_ kind: ShotHistory.Kind, _ bytes: Int) -> ShotHistory.Item {
      var made = ShotHistory.Item(
        id: UUID(), kind: kind, createdAt: .now, pixelSize: CGSize(width: 10, height: 10), scale: 2)
      made.bytes = bytes
      return made
    }
    let text = ShotHistoryModel.summary([made(.shot, 1000), made(.shot, 2000), made(.video, 0)])
    #expect(text.contains("截图 × 2") && text.contains("录屏 × 1"))
    #expect(text.contains("KB"), "没写一共多大：\(text)")
    #expect(ShotHistoryModel.summary([]) == "")
  }

  /// 一行几张、方向键挪到第几张（纯函数）
  @Test func gridStepping() {
    // .adaptive(minimum: 168)、间距 12、两边各留 16
    #expect(ShotHistoryModel.columns(width: 420, card: 168, spacing: 12, padding: 16) == 2)
    #expect(ShotHistoryModel.columns(width: 680, card: 168, spacing: 12, padding: 16) == 3)
    #expect(ShotHistoryModel.columns(width: 100, card: 168, spacing: 12, padding: 16) == 1)
    // 夹在两头、不绕圈
    #expect(ShotHistoryModel.stepped(from: 0, by: -1, count: 5) == 0)
    #expect(ShotHistoryModel.stepped(from: 4, by: 1, count: 5) == 4)
    #expect(ShotHistoryModel.stepped(from: 1, by: 3, count: 5) == 4)
    #expect(ShotHistoryModel.stepped(from: 0, by: 1, count: 0) == 0)
  }

  /// 窗口建得出来、标题对，关掉之后不再可见
  @Test func windowOpens() throws {
    let (history, root) = try makeHistory()
    defer { try? FileManager.default.removeItem(at: root) }
    let window = ShotHistoryWindow(model: ShotHistoryModel(history: history), frameName: nil)
    #expect(window.window.title == "截图历史")
    #expect(window.window.contentMinSize.width >= 720)
    window.window.close()
    #expect(!window.isVisible)
  }

  /// 清理：过期的删掉，从新到旧累计超过上限的删掉；两个上限给 0 就都不清（拍板 A3）
  @Test func staleByAgeAndSize() {
    let now = Date(timeIntervalSinceReferenceDate: 800_000_000)
    func item(_ daysAgo: Double, _ bytes: Int) -> ShotHistory.Item {
      ShotHistory.Item(
        id: UUID(), kind: .shot, createdAt: now.addingTimeInterval(-daysAgo * 86400),
        pixelSize: CGSize(width: 10, height: 10), scale: 2, bytes: bytes)
    }
    let fresh = item(1, 100)
    let old = item(40, 100)
    let middle = item(10, 100)
    let byAge = ShotHistory.stale([fresh, old, middle], now: now, days: 30, limit: 0)
    #expect(byAge == [old.id])
    // 上限 250：从新到旧第三条就超了
    let bySize = ShotHistory.stale([fresh, middle, item(20, 100)], now: now, days: 0, limit: 250)
    #expect(bySize.count == 1)
    // 上限比一张图还小：最新那条照样留着（刚截完的不能当场没了）
    let tiny = ShotHistory.stale([fresh, middle], now: now, days: 0, limit: 1)
    #expect(tiny == [middle.id])
    #expect(ShotHistory.stale([fresh, old, middle], now: now, days: 0, limit: 0).isEmpty)
  }

  /// 记一条之后自己清一遍，上限按 MB 算（第三轮体检 R9）：两条各约 0.4 MB、上限 1 MB 都留着（当成字节的话会删到只剩
  /// 一条）；头一条长到 2 MB 后再记一条，它当场被删掉（连图一起）
  @Test func prunesAfterRecording() async throws {
    let (history, root) = try makeHistory()
    defer { try? FileManager.default.removeItem(at: root) }
    history.defaults.set(1, forKey: Prefs.shotHistoryMegabytes)
    let first = try #require(await history.record(image(), scale: 2))
    _ = await history.record(image(), scale: 2)
    history.seed(history.items.map { modified($0, bytes: 400_000) })
    // 设置里改上限之前先干跑（第四轮体检 E24）：上限 1 MB 不删，改成「不限」也不删；超了的那一档报几条
    #expect(history.pruneCount(days: 0, megabytes: 1) == 0)
    #expect(history.pruneCount(days: 0, megabytes: 0) == 0)
    history.prune()
    #expect(history.items.count == 2)
    history.seed(history.items.map { $0.id == first ? modified($0, bytes: 2 * 1024 * 1024) : $0 })
    #expect(history.pruneCount(days: 0, megabytes: 1) == 1)
    #expect(history.items.count == 2)  // 干跑不删
    history.seed(history.items.map { modified($0, bytes: 400_000) })
    history.seed(history.items.map { $0.id == first ? modified($0, bytes: 2 * 1024 * 1024) : $0 })
    _ = await history.record(image(), scale: 2)
    #expect(history.items.count == 2 && !history.items.contains { $0.id == first })
    try await waitUntil { !FileManager.default.fileExists(atPath: history.url(for: first).path) }
    #expect(!FileManager.default.fileExists(atPath: history.url(for: first).path))
  }

  // MARK: 马赛克打进存下的原图（第四轮体检 E6）

  /// 每一列颜色都不一样的图（马赛克打上去看得出变了）
  private func pattern(width: Int = 400, height: Int = 300) -> CGImage {
    let context = CGContext(
      data: nil, width: width, height: height, bitsPerComponent: 8, bytesPerRow: 0,
      space: CGColorSpace(name: CGColorSpace.sRGB)!,
      bitmapInfo: CGImageAlphaInfo.premultipliedFirst.rawValue
        | CGBitmapInfo.byteOrder32Little.rawValue)!
    for x in 0..<width {
      for y in stride(from: 0, to: height, by: 10) {
        context.setFillColor(
          CGColor(
            srgbRed: CGFloat(x % 7) / 6, green: CGFloat(y % 13) / 12,
            blue: CGFloat((x + y) % 5) / 4,
            alpha: 1))
        context.fill(CGRect(x: x, y: y, width: 1, height: 10))
      }
    }
    return context.makeImage()!
  }

  /// 图上一块（点，原点左下，scale 2）的像素，统一画进 sRGB 位图再取（PNG 读回来的格式不一样也能比）
  private static func pixels(of image: CGImage, in rect: CGRect, scale: CGFloat = 2) -> [UInt8] {
    let (width, height) = (image.width, image.height)
    let context = CGContext(
      data: nil, width: width, height: height, bitsPerComponent: 8, bytesPerRow: width * 4,
      space: CGColorSpace(name: CGColorSpace.sRGB)!,
      bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)!
    context.draw(image, in: CGRect(x: 0, y: 0, width: width, height: height))
    let data = context.data!.assumingMemoryBound(to: UInt8.self)
    let left = Int(rect.minX * scale)
    let right = Int(rect.maxX * scale)
    let top = height - Int(rect.maxY * scale)  // 行从上往下
    let bottom = height - Int(rect.minY * scale)
    var out: [UInt8] = []
    for row in top..<bottom {
      out.append(
        contentsOf: UnsafeBufferPointer(
          start: data + row * width * 4 + left * 4, count: (right - left) * 4))
    }
    return out
  }

  /// 等 update 在后台的那几步（打码写原图、写缩略图）做完：它做完会把 edits 里这一条清掉。按轮数等，最多约 10 秒
  /// （全量单测满载时写盘、编码都会慢）
  private func waitForEdit(_ history: ShotHistory, _ id: UUID) async throws {
    for _ in 0..<400 where history.edits[id] != nil {
      try await Task.sleep(for: .milliseconds(25))
    }
    #expect(history.edits[id] == nil, "update 在后台的几步 10 秒还没做完")
  }

  /// 截图那条路（record）：马赛克打进存下的原图——马赛克那一块的像素和合成出来的成品一样、和原图不一样；标注里没有
  /// 马赛克，别的标注照旧留着能改；原图 + 剩下的标注合成出来还是当初那张成品
  @Test func recordBakesMosaicIntoTheOriginal() async throws {
    let (history, root) = try makeHistory()
    defer { try? FileManager.default.removeItem(at: root) }
    let original = pattern()
    let area = CGRect(x: 20, y: 20, width: 60, height: 40)
    let mosaic = Annotation(shape: .mosaic(area))
    let box = Annotation(shape: .rectangle(CGRect(x: 120, y: 80, width: 50, height: 40)))
    let composed = ShotHistory.compose(original, annotations: [mosaic, box], scale: 2)
    let id = try #require(
      await history.record(
        original, composed: composed, scale: 2, annotations: [mosaic, box]))
    #expect(history.item(id)?.annotations == [box])
    #expect(!(history.item(id)?.annotations.contains { $0.tool == .mosaic } ?? true))
    let stored = try #require(await history.image(for: id))
    #expect(Self.pixels(of: stored, in: area) == Self.pixels(of: composed, in: area))
    #expect(Self.pixels(of: stored, in: area) != Self.pixels(of: original, in: area))
    // 框没打进去（还能改）
    let boxArea = CGRect(x: 110, y: 70, width: 70, height: 60)
    #expect(Self.pixels(of: stored, in: boxArea) == Self.pixels(of: original, in: boxArea))
    let whole = CGRect(x: 0, y: 0, width: 200, height: 150)
    #expect(
      Self.pixels(of: ShotHistory.compose(stored, annotations: [box], scale: 2), in: whole)
        == Self.pixels(of: composed, in: whole))
    // 只有马赛克：标注空了
    let only = try #require(
      await history.record(
        original, composed: ShotHistory.compose(original, annotations: [mosaic], scale: 2),
        scale: 2, annotations: [mosaic]))
    #expect(history.item(only)?.annotations == [])
  }

  /// 长截图 / 长图标注 / 改标注回写那几条路（update）：新画的马赛克同样打进原图、不进标注；给了遮罩里那张原图就用它，
  /// 没给读盘（已经打过的码留着，再打一块）；之后照旧能改别的标注
  @Test func updateBakesMosaicIntoTheOriginal() async throws {
    let (history, root) = try makeHistory()
    defer { try? FileManager.default.removeItem(at: root) }
    let original = pattern()
    let id = try #require(
      await history.record(original, composed: original, scale: 2, kind: .scroll))
    let first = CGRect(x: 10, y: 90, width: 50, height: 40)
    let arrow = Annotation(shape: .arrow(from: CGPoint(x: 100, y: 20), to: CGPoint(x: 180, y: 60)))
    let drawn = [arrow, Annotation(shape: .mosaic(first))]
    let composed = ShotHistory.compose(original, annotations: drawn, scale: 2)
    history.update(id, annotations: drawn, composed: composed, original: original)
    // 原图打好码之前马赛克先留在标注里（这时拷贝、钉图、拖出去合成的都带着码）
    #expect(history.item(id)?.annotations == drawn)
    try await waitForEdit(history, id)
    #expect(history.item(id)?.annotations == [arrow])
    let baked = try #require(await history.image(for: id))
    #expect(Self.pixels(of: baked, in: first) == Self.pixels(of: composed, in: first))
    #expect(Self.pixels(of: baked, in: first) != Self.pixels(of: original, in: first))
    // 再打一块（不给原图：读盘上已经打过码的那张）
    let second = CGRect(x: 120, y: 90, width: 50, height: 40)
    let more = [arrow, Annotation(shape: .mosaic(second))]
    try await update(history, id, more)
    try await waitForEdit(history, id)
    #expect(history.item(id)?.annotations == [arrow])
    let expected = Self.pixels(
      of: ShotHistory.compose(baked, annotations: more, scale: 2), in: second)
    let twice = try #require(await history.image(for: id))
    #expect(Self.pixels(of: twice, in: second) == expected)
    #expect(Self.pixels(of: twice, in: first) == Self.pixels(of: composed, in: first))
    #expect(history.item(id)?.bytes ?? 0 > 0)
    // 只动别的标注：照旧只改标注
    let moved = Annotation(shape: .arrow(from: CGPoint(x: 90, y: 20), to: CGPoint(x: 180, y: 70)))
    try await update(history, id, [moved])
    #expect(history.item(id)?.annotations == [moved])
  }

  /// 标注里裁过（第四轮体检 X17 评审）：原图换成裁好的那张、尺寸跟着改、当初框的那一块清掉，标注是平移过的；
  /// 只裁、标注没变也要回写；写完盘之前读到的还是旧原图 + 旧标注
  @Test func updateCroppedRewritesTheOriginal() async throws {
    let (history, root) = try makeHistory()
    defer { try? FileManager.default.removeItem(at: root) }
    let original = pattern()
    let id = try #require(
      await history.record(
        original, composed: original, scale: 2, frame: CGRect(x: 10, y: 10, width: 200, height: 150)
      ))
    let cut = try #require(original.cropping(to: CGRect(x: 40, y: 30, width: 200, height: 120)))
    // 只裁、没有标注
    history.update(id, annotations: [], composed: cut, original: cut, cropped: true)
    #expect(history.item(id)?.pixelSize == CGSize(width: 400, height: 300))
    try await waitForEdit(history, id)
    let item = try #require(history.item(id))
    #expect(item.pixelSize == CGSize(width: 200, height: 120))
    #expect(item.frame == nil)
    let stored = try #require(await history.image(for: id))
    let whole = CGRect(x: 0, y: 0, width: 100, height: 60)  // 点（scale 2）
    #expect(stored.width == 200 && stored.height == 120)
    #expect(Self.pixels(of: stored, in: whole) == Self.pixels(of: cut, in: whole))
    // 裁好之后再画：标注在裁好的图的坐标里，合成出来就是这张的大小
    let arrow = Annotation(shape: .arrow(from: CGPoint(x: 10, y: 10), to: CGPoint(x: 80, y: 40)))
    let composed = ShotHistory.compose(cut, annotations: [arrow], scale: 2)
    history.update(id, annotations: [arrow], composed: composed, original: cut, cropped: true)
    try await waitForEdit(history, id)
    let again = try #require(history.item(id))
    #expect(again.annotations == [arrow])
    let redone = try #require(await history.composed(again))
    #expect(Self.pixels(of: redone, in: whole) == Self.pixels(of: composed, in: whole))
  }

  /// 打码写原图失败（文件夹只读；闪退同理）：马赛克留在标注里，从历史拷贝 / 钉图 / 拖出去合成出来的还是打了码的，
  /// 不露出明文（E6 评审：原来先把马赛克从标注里拿掉、再在后台写原图）
  @Test func mosaicStaysWhenTheOriginalCannotBeWritten() async throws {
    let (history, root) = try makeHistory()
    defer { try? FileManager.default.removeItem(at: root) }
    let original = pattern()
    let id = try #require(await history.record(original, composed: original, scale: 2))
    let folder = history.url(for: id).deletingLastPathComponent()
    try FileManager.default.setAttributes([.posixPermissions: 0o555], ofItemAtPath: folder.path)
    defer {
      try? FileManager.default.setAttributes([.posixPermissions: 0o755], ofItemAtPath: folder.path)
    }
    let area = CGRect(x: 30, y: 40, width: 60, height: 40)
    let drawn = [Annotation(shape: .mosaic(area))]
    let masked = ShotHistory.compose(original, annotations: drawn, scale: 2)
    history.update(id, annotations: drawn, composed: masked, original: original)
    try await waitForEdit(history, id)
    let item = try #require(history.item(id))
    #expect(item.annotations == drawn)
    let composed = try #require(await history.composed(item))
    #expect(Self.pixels(of: composed, in: area) == Self.pixels(of: masked, in: area))
    #expect(Self.pixels(of: composed, in: area) != Self.pixels(of: original, in: area))
    // 拖出去的那份同样带着码（没画别的标注时会克隆原图——这时原图没打码，不能克隆它）
    let (_, dragged) = try await dragged(history, id)
    #expect(Self.pixels(of: dragged, in: area) == Self.pixels(of: masked, in: area))
  }

  private func modified(_ item: ShotHistory.Item, bytes: Int) -> ShotHistory.Item {
    var item = item
    item.bytes = bytes
    return item
  }
}

/// 屏幕外的窗口：不让 AppKit 把它拽回屏幕里（同 NotesWindowTests）
private final class Offscreen: NSWindow {
  override func constrainFrameRect(_ frameRect: NSRect, to screen: NSScreen?) -> NSRect {
    frameRect
  }
}
