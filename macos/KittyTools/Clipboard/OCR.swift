// 图片文字识别（Vision，设备端）：剪贴板图片（让截图里的文字能被搜索到）、截图翻译、识字、一键打码共用；识字还认二维码 / 条码。
// 剪贴板图片的后台识字放在子进程里（第二轮体检 M2，文件末尾「子进程识字」）：识字模型一加载就常驻 45–52 MB，
// 让它跟着子进程退掉；截图翻译、识字、钉图这些当场要结果的照旧在进程内识——连着识的时候模型留着（热的 0.2 s，
// 重新加载 0.4–0.6 s），闲下来由空闲回收放掉（「放掉识字模型」一节，2026-10-07）；设置里关掉「空闲时释放识字模型」的
// 不放，开着截图或翻译时启动就在后台预热（「本次运行的前台识字模型」一节，PR #39）。
// 分段（体检 A32）：先把 Vision 拆开的同一行接回去，再按行框的纵向间距、句末短行和列表记号切段，段内的行按中日文 / 其它文字的规则接起来；截图翻译总是按段送去翻，
// 识字按设置 › 截图的开关；翻译的「把同一段里的换行接起来」调这里的 joiningLines（纯文本按空行分段），段内接行和识字同一个 joinLine。

import CoreText
import Foundation
import ImageIO
import OSLog
import Synchronization
import Vision

nonisolated enum OCR {
  /// 剪贴板入库文字上限：超大图可能识别出巨量文字（截图翻译不套，翻译那边另有 32KB 上限）
  static let maxCharacters = 4096

  /// 识别失败返回 nil；图里没有文字返回 ""
  @concurrent static func recognizeText(in url: URL) async -> String? {
    enter()
    defer { leave() }
    guard let data = try? Data(contentsOf: url) else { return nil }
    return try? await text(in: data)
  }

  /// 一个图片文件里的字，一行一行按认出来的顺序拼起来、截到 maxCharacters（剪贴板、截图历史的后台识字，只拿来搜索）。
  /// 自己解出来好切段认（bands）；带着转正信息的照片、解不出来的照旧把文件交给 Vision，它认得里面记的方向
  private static func text(in data: Data) async throws -> String {
    var texts: [String]
    if let source = CGImageSourceCreateWithData(data as CFData, nil),
      let properties = CGImageSourceCopyPropertiesAtIndex(source, 0, nil) as? [CFString: Any],
      properties[kCGImagePropertyOrientation] as? Int ?? 1 == 1,
      let image = CGImageSourceCreateImageAtIndex(
        source, 0, [kCGImageSourceShouldCacheImmediately: true] as CFDictionary)
    {
      texts = try await readLines(in: image) { read, _ in
        read.topCandidates(1).first.map { [Line(text: $0.string, box: read.boundingBox.cgRect)] }
          ?? []
      }.map(\.text)
    } else {
      texts = try await request().perform(on: data).compactMap {
        $0.topCandidates(1).first?.string
      }
    }
    texts = texts.map { $0.trimmingCharacters(in: .whitespaces) }.filter { !$0.isEmpty }
    return String(texts.joined(separator: "\n").prefix(maxCharacters))
  }

  /// 截图翻译、识字：带行框的一行行（Vision 顺序，左右分栏时先左栏后右栏；同一行被拆开的碎块已经接回去，见 mergingRows）；
  /// 识别失败 nil、没有文字 []
  /// droppingIcons：截图翻译盖回截图上时用——去掉图标被认成的单字（droppingIconLines），并把 Vision 粘成一行的
  /// 横排菜单按大空隙拆开（splitWideGaps，PR #69）
  @concurrent static func recognizeLines(in image: CGImage, droppingIcons: Bool = false) async
    -> [Line]?
  {
    enter()
    defer { leave() }
    let lines = try? await readLines(in: image) { observation, size -> [Line] in
      guard let candidate = observation.topCandidates(1).first else { return [] }
      let text = candidate.string.trimmingCharacters(in: .whitespaces)
      guard !text.isEmpty else { return [] }
      // 截图翻译盖回时：先把同一行里被 Vision 粘在一起的横向菜单 / 多列短标签按大空隙拆开
      if droppingIcons {
        let split = splitWideGaps(
          candidate: candidate, box: observation.boundingBox.cgRect, imageSize: size)
        if !split.isEmpty { return split }
      }
      // 每个拉丁字母 / 数字组成的词各自的框：截图翻译要知道哪些词原来在行内代码块里（看词底下的颜色），
      // 译文里还留着这个词时把代码块跟着画过去
      let words = candidate.string.matches(of: wordPattern).compactMap { match -> Word? in
        guard let box = candidate.boundingBox(for: match.range)?.boundingBox.cgRect else {
          return nil
        }
        return Word(text: String(match.output), box: box)
      }
      return [Line(text: text, box: observation.boundingBox.cgRect, words: words)]
    }
    guard let lines else { return nil }
    let size = CGSize(width: image.width, height: image.height)
    // 去图标要在接回同一行的碎块之前：不然图标先并进旁边的字里
    return mergingRows(
      droppingIcons ? droppingIconLines(lines, imageSize: size) : lines, imageSize: size)
  }

  /// 截图原位覆盖专用：Vision 常把同一水平线上的多个独立菜单项（如 `Author ▾ Label ▾ Projects ▾ Milestones`）
  /// 识别成一整条 observation，甚至把中间的下拉箭头认成 `-` 或 `·`。
  /// 按相邻词的像素横向空隙拆分，并丢弃夹在空隙中间的孤立装饰符号，让每个标签留在原位。
  private static func splitWideGaps(
    candidate: RecognizedText, box: CGRect, imageSize: CGSize
  ) -> [Line] {
    let raw = candidate.string
    guard imageSize.width > 0, imageSize.height > 0 else { return [] }
    struct Token {
      var text: String
      var range: Range<String.Index>
      var box: CGRect
      var isSymbolOnly: Bool
    }
    let tokens: [Token] = raw.matches(of: /\S+/).compactMap { match in
      guard let rect = candidate.boundingBox(for: match.range)?.boundingBox.cgRect else {
        return nil
      }
      let s = String(match.output)
      let hasContent = s.unicodeScalars.contains {
        CharacterSet.letters.contains($0) || CharacterSet.decimalDigits.contains($0)
      }
      return Token(text: s, range: match.range, box: rect, isSymbolOnly: !hasContent)
    }
    guard tokens.count >= 2 else { return [] }
    let lineH = max(1, box.height * imageSize.height)
    // 判断某个孤立短符号是否是夹在两个菜单项之间的分隔符/下拉箭头（如 `-`、`·`、`▾`、`•`）
    func isSeparatorToken(_ index: Int) -> Bool {
      let token = tokens[index]
      guard token.isSymbolOnly, token.text.count <= 2, index > 0, index < tokens.count - 1 else {
        return false
      }
      let prev = tokens[index - 1]
      let next = tokens[index + 1]
      let leftGap = (token.box.minX - prev.box.maxX) * imageSize.width
      let rightGap = (next.box.minX - token.box.maxX) * imageSize.width
      let spanGap = (next.box.minX - prev.box.maxX) * imageSize.width
      // 两侧都有明显空白、或跨越了超过 1.45 倍行高，说明不是正常标点 / 连接符
      return (leftGap >= 0.35 * lineH && rightGap >= 0.35 * lineH) || spanGap >= 1.45 * lineH
    }

    var groups: [[Token]] = [[]]
    var didSplit = false
    for index in tokens.indices {
      if isSeparatorToken(index) {
        if !groups[groups.count - 1].isEmpty { groups.append([]) }
        didSplit = true
        continue
      }
      let token = tokens[index]
      if let last = groups[groups.count - 1].last {
        let gap = (token.box.minX - last.box.maxX) * imageSize.width
        if gap > 1.35 * lineH {
          groups.append([])
          didSplit = true
        }
      }
      groups[groups.count - 1].append(token)
    }
    guard didSplit else { return [] }

    let allWords: [Word] = raw.matches(of: wordPattern).compactMap { match in
      guard let rect = candidate.boundingBox(for: match.range)?.boundingBox.cgRect else {
        return nil
      }
      return Word(text: String(match.output), box: rect)
    }
    return groups.compactMap { group -> Line? in
      guard let first = group.first, let last = group.last else { return nil }
      let text = String(raw[first.range.lowerBound..<last.range.upperBound])
        .trimmingCharacters(in: .whitespaces)
      guard !text.isEmpty else { return nil }
      var unionBox = CGRect.null
      for t in group { unionBox = unionBox.union(t.box) }
      guard !unionBox.isNull else { return nil }
      let words = allWords.filter {
        $0.box.midX >= unionBox.minX - 0.002 && $0.box.midX <= unionBox.maxX + 0.002
      }
      return Line(text: text, box: unionBox, words: words)
    }
  }

  /// 一键打码（2026-11-12 拍板 C5）：识字后每一行里要打码的那几段（Redaction.matches）各自的框（归一化、原点左下，
  /// 同 Vision）；识别失败 nil、没找到 []。按候选文字里的字符范围取框，取不到就盖整行（隐私功能，宁可多盖）
  @concurrent static func redactionBoxes(in image: CGImage) async -> [CGRect]? {
    await foreground.beginUse()?.value
    enter()
    defer { leave() }
    // 找什么要看整张图的行（折行的密钥、私钥块从 BEGIN 那行往下一路盖），所以先切段认完、接好了再找；
    // 候选字留在外面，行里带着它的序号（切口上那一行接好以后只剩一份）
    var reads: [(text: RecognizedText, box: CGRect)] = []
    let lines = try? await readLines(in: image) { observation, _ in
      guard let text = observation.topCandidates(1).first else { return [] }
      let box = observation.boundingBox.cgRect
      reads.append((text, box))
      let index = Word(text: "\(reads.count - 1)", box: box)
      return [Line(text: text.string, box: box, words: [index])]
    }
    guard let lines else { return nil }
    let size = CGAffineTransform(scaleX: CGFloat(image.width), y: CGFloat(image.height))
    let rows = lines.map { Redaction.Row(text: $0.text, box: $0.box.applying(size)) }
    return zip(lines, Redaction.matches(in: rows)).flatMap { line, ranges -> [CGRect] in
      guard let index = line.words.first.flatMap({ Int($0.text) }) else { return [] }
      let (text, box) = reads[index]
      let scale = line.box.height / box.height  // 那一段的归一化坐标 → 整张图的
      return ranges.map { range in
        guard let part = text.boundingBox(for: range)?.boundingBox.cgRect else { return line.box }
        return CGRect(
          x: part.minX, y: line.box.minY + (part.minY - box.minY) * scale,
          width: part.width, height: part.height * scale)
      }
    }
  }

  /// 整行只有一个字、字框接近正方形（宽高差不到两成）、又比正文（中位行高）高出三成以上的：多半是图标被认成了字
  /// （首页的剪贴板图标认成「目」，2026-11-08 拍板 F1），去掉——不然它跟着去字，图标就被擦了。
  /// 正文大小的单字标签不受影响。只在截图翻译盖回截图上时用（recognizeLines 的 droppingIcons）：那边去掉只是不翻、不擦，原样留着；
  /// 截图识字不用——大号的单字（章节的「序」、评级的「A」）是真字，复制结果里少了它就丢了东西（评审实测）。纯函数，配单测。
  /// 拍板时还有「行首单独一个拉丁字母、方、和后面隔得开」（放大镜认成「Q 搜索设置」）：评审在真截图上实测 Vision 把
  /// 两个词中间的空白分给两边的框，隔开多少量不出来，方不方也分不出「A」「M」这类真字母，会删掉表格列标、选项字母，没做
  static func droppingIconLines(_ lines: [Line], imageSize: CGSize) -> [Line] {
    let heights = lines.map(\.box.height).sorted()
    guard !heights.isEmpty else { return lines }
    let median = heights[heights.count / 2]
    return lines.filter { line in
      guard line.text.count == 1, line.box.height > 1.3 * median else { return true }
      let width = line.box.width * imageSize.width
      let height = line.box.height * imageSize.height
      return abs(width - height) > 0.2 * max(width, height)
    }
  }

  /// 把同一视觉行里被 Vision 拆开的碎块接回一行（纯函数，配单测）。Vision 在底色、间距变的地方会把一行切开：
  /// 网页里的行内代码块（`(e.g., high, medium` / `low ), review tier` / `balanced,` / `max ),` 是同一行的四块）、
  /// 单独认出来的项目符号 `•`。不接的话后面切段一碰到「和上一块并排」就断，一句话碎成几段，段框、行高、行宽的中位数也跟着歪
  /// （2026-11-06 截图翻译的排版问题）。只接 Vision 顺序里**挨着**的两块，且要同时满足：纵向重叠过半（同一行）、
  /// 横向空隙不超过 1.2 倍行高（隔得更远的是并排的另一栏，照旧分开）。文字按左右顺序用 joinLine 接，框取并集。
  /// 比较空隙要用像素：归一化坐标横竖两个方向的单位不一样
  static func mergingRows(_ lines: [Line], imageSize: CGSize) -> [Line] {
    guard imageSize.width > 0, imageSize.height > 0 else { return lines }
    var result: [Line] = []
    for line in lines {
      guard let last = result.last else {
        result.append(line)
        continue
      }
      let overlap = min(last.box.maxY, line.box.maxY) - max(last.box.minY, line.box.minY)
      let sameRow = overlap >= 0.5 * min(last.box.height, line.box.height)
      let height = max(last.box.height, line.box.height) * imageSize.height
      // 两块之间的横向空隙（像素）：在右边是 line.minX - last.maxX，在左边是 last.minX - line.maxX；
      // 稍微叠在一起（行框的毛边）算挨着，叠得多的不是左右关系
      let rightGap = (line.box.minX - last.box.maxX) * imageSize.width
      let leftGap = (last.box.minX - line.box.maxX) * imageSize.width
      let touches = { (gap: CGFloat) in gap >= -0.5 * height && gap <= 1.2 * height }
      guard sameRow, touches(rightGap) || touches(leftGap) else {
        result.append(line)
        continue
      }
      let ordered = touches(rightGap) ? [last, line] : [line, last]
      result[result.count - 1] = Line(
        text: joinLine(ordered.map(\.text)), box: last.box.union(line.box),
        words: ordered.flatMap(\.words))
    }
    return result
  }

  /// 行首的列表记号（`•`、`-`、`1.`、`①` 这类）连同后面的空白；不是列表项返回 nil。切段时列表项另起一段，
  /// 截图翻译排译文时按它的宽度做悬挂缩进。「1.」后面没有空格也算（Vision 在中文里常把它丢掉：「1.Alt+Shift+A截图」，
  /// 2026-11-10 用户报有序列表并成了一段），但紧跟着数字、点的不算（「3.14」「1.5倍」「192.168…」）
  static func listMarker(_ text: String) -> Substring? {
    text.prefixMatch(
      of:
        /(?:[•◦▪▫‣●○■□·・]|[-*–]\s|\d{1,3}[.)](?:\s|(?=[^\d\s.)]))|\d{1,3}、|[(（]\d{1,3}[)）]|[①-⑳])\s*/
    )?.0
  }

  /// 识别出的一行：文字 + 行框（归一化坐标、原点左下，同 Vision）+ 其中拉丁字母 / 数字组成的词各自的框
  struct Line: Equatable, Sendable {
    var text: String
    var box: CGRect
    var words: [Word] = []
  }

  /// 一个词和它的框（Vision 给的框是归一化坐标；截图翻译换成像素后用同一个类型）
  struct Word: Equatable, Sendable {
    var text: String
    var box: CGRect
  }

  /// 词：拉丁字母、数字、下划线开头和结尾，中间可以有 `.` `-`（`total_comments_evaluated`、`v1.2`、`dark-mode`）
  /// （Regex 不是 Sendable，存成静态常量过不了 Swift 6 的并发检查，每次现做一个）
  private static var wordPattern: Regex<Substring> {
    /[A-Za-z0-9_](?:[A-Za-z0-9_.\-]*[A-Za-z0-9_])?/
  }

  /// 只开自动识别语种、不给语言提示。实测：写死简中 / 繁中 / 英文会丢日文假名、韩文识别为空、
  /// 俄文变拉丁乱码（PLAN §11 #21）；给第一 / 第二语言作提示，中日韩混排图里日文、韩文整行丢失
  private static func request() -> RecognizeTextRequest {
    var request = RecognizeTextRequest()
    request.recognitionLevel = .accurate  // .fast 不支持中日韩
    request.usesLanguageCorrection = true
    request.automaticallyDetectsLanguage = true
    request.recognitionLanguages = []
    return request
  }

  // MARK: 切段认（2026-12-30）

  /// 图越大系统看得越粗，小字先没了：1400 宽、26 像素的字，整张给它 3000 高漏一成、6000 高漏八成、8500 高一行都没有
  /// （27.3 实测）。所以长图切成这么高的一段段认，相邻两段叠 bandOverlap——切口上那一行在另一段里是完整的
  static let bandHeight = 1280
  static let bandOverlap = 96

  /// 从上往下切成哪几段（像素行）；不长的就整张一段。纯函数，配单测。
  /// ponytail: 左右分栏的长图，切开以后是一段左栏一段右栏地接着；有人要再按栏排
  static func bandRows(width: Int, height: Int) -> [Range<Int>] {
    guard height > 2 * bandHeight, height > width else { return [0..<height] }
    return stride(from: 0, to: height - bandOverlap, by: bandHeight - bandOverlap).map {
      $0..<min($0 + bandHeight, height)
    }
  }

  /// 图里横着的一段，和在它里面认出来的
  private struct Band {
    var rows: Range<Int>
    var reads: [RecognizedTextObservation]
  }

  /// 认一张图，得到一行行（框是整张图的归一化坐标）。line：把 Vision 的一块变成行，框按那一段的归一化坐标给（同 Vision），
  /// 另给那一段的像素大小
  private static func readLines(
    in image: CGImage, _ line: (RecognizedTextObservation, CGSize) -> [Line]
  ) async throws -> [Line] {
    let rows = bandRows(width: image.width, height: image.height)
    // 三段一起认：整套 25 段从约 15 秒降到 5 秒上下，再多不见快
    let bands = try await withThrowingTaskGroup(of: (Int, [Band]).self) { group in
      var found = [[Band]](repeating: [], count: rows.count)
      for (index, part) in rows.enumerated() {
        if index >= 3, let (done, bands) = try await group.next() { found[done] = bands }
        group.addTask { (index, try await read(image, part)) }
      }
      for try await (index, bands) in group { found[index] = bands }
      return found.flatMap { $0 }
    }
    let height = CGFloat(image.height)
    return stitching(
      bands.map { band in
        let size = CGSize(width: image.width, height: band.rows.count)
        let bottom = 1 - CGFloat(band.rows.upperBound) / height
        let place = CGAffineTransform(
          a: 1, b: 0, c: 0, d: size.height / height, tx: 0, ty: bottom)
        return (
          bottom,
          band.reads.flatMap { line($0, size) }.map { line in
            Line(
              text: line.text, box: line.box.applying(place),
              words: line.words.map { Word(text: $0.text, box: $0.box.applying(place)) })
          }
        )
      }, overlap: CGFloat(bandOverlap) / height)
  }

  /// 认一段；一个字都没认出来、又不算矮的，上下切两半各认一遍（最多三层）。系统先粗看一眼有没有字，看不出来当场就交回空的：
  /// 2880 × 1800 的整屏、26 像素的字原来是 0 行，切开以后出来八成；真没有字的图多花约半秒（27.3 实测）。
  /// ponytail: 字只占左边一小条、右边大片空白的宽图，切到最矮还可能有一段是空的（左右也切开就都认得出，但会把一行字切断）
  private static func read(
    _ image: CGImage, _ rows: Range<Int>, halving: Int = 3
  ) async throws -> [Band] {
    try Task.checkCancellation()
    let area = CGRect(x: 0, y: rows.lowerBound, width: image.width, height: rows.count)
    guard let part = rows.count == image.height ? image : image.cropping(to: area) else {
      return []
    }
    let first = try await request().perform(on: part)
    // 先切，切到底了才放大：空白的段不会每一层都白放大一遍
    guard first.isEmpty, halving > 0, rows.count > 4 * bandOverlap else {
      return [Band(rows: rows, reads: try await rereadingSmall(first, in: part))]
    }
    let half = (rows.count + bandOverlap) / 2
    return try await read(image, rows.lowerBound..<rows.lowerBound + half, halving: halving - 1)
      + read(image, rows.upperBound - half..<rows.upperBound, halving: halving - 1)
  }

  /// 各段的行接成一张图的（纯函数，配单测；框都是整张图的归一化坐标，bottom 是那一段的下沿）：贴着下沿的一行是被切断的，
  /// 不要——叠着的那一截装得下它，下一段里是完整的（装不下的大字留着）；下一段里和上一段重了的也不要
  static func stitching(
    _ bands: [(bottom: CGFloat, lines: [Line])], overlap: CGFloat
  ) -> [Line] {
    var result: [Line] = []
    var above: [Line] = []
    for (index, band) in bands.enumerated() {
      above = band.lines.filter { line in
        let height = line.box.height
        let isCut =
          index < bands.count - 1 && line.box.minY - band.bottom < 0.15 * height
          && height < 0.8 * overlap
        return !isCut && !above.contains { isSameLine($0.box, line.box) }
      }
      result += above
    }
    return result
  }

  /// 两段里认出来的是不是同一行：上下、左右都重了一半以上（按小的那个算）
  private static func isSameLine(_ a: CGRect, _ b: CGRect) -> Bool {
    let both = a.intersection(b)
    return both.width >= 0.5 * min(a.width, b.width)
      && both.height >= 0.5 * min(a.height, b.height)
  }

  /// 第一遍认出来的字太小（readsBetterEnlarged）、或者一个字都没有的，放大一倍再识，用后一份（2026-12-30）。
  /// 行框是归一化的，放不放大都一样；第二遍没成、什么都没有时照旧用第一遍的
  private static func rereadingSmall(
    _ first: [RecognizedTextObservation], in image: CGImage
  ) async throws -> [RecognizedTextObservation] {
    let lines = first.compactMap { observation in
      observation.topCandidates(1).first.map {
        Line(text: $0.string, box: observation.boundingBox.cgRect)
      }
    }
    guard readsBetterEnlarged(lines, imageSize: CGSize(width: image.width, height: image.height)),
      let large = enlarged(image), let second = try? await request().perform(on: large),
      !second.isEmpty
    else { return first }
    return second
  }

  /// 字小得放大一倍再认更准（纯函数，配单测）：一半以上的行是 12 像素以下的西文、或者 8 像素以下的中日韩文，
  /// 或者一行都没认出来。2026-12-30 本机实测（每档六句，像素字号 → 原样 / 放大）：英文 7 是 40% / 99%，9 是 97% / 100%，
  /// 10 是 89% / 100%，11 是 65% / 100%，12 起都是 100%；中文 7 是 51% / 84%，8 是 61% / 89%，9–11 反而差两三个百分点。
  /// Vision 给的可信度不管用（认错三成的那张全是 1.0）。Retina 屏的字都比这大，等于只管 1 倍的外接屏。
  /// ponytail: 只管长边 1400 像素以内的图（放大后 2600 以内都量过是 100%，到 3200 就和不放大一样错）；整屏的小字要切块再认
  static func readsBetterEnlarged(_ lines: [Line], imageSize: CGSize) -> Bool {
    guard max(imageSize.width, imageSize.height) <= 1400 else { return false }
    let sizes = lines.compactMap(emSize)
    let small = sizes.count { $0.size * imageSize.width <= ($0.cjk ? 8.5 : 12.4) }
    return lines.isEmpty || small * 2 > sizes.count
  }

  private static func enlarged(_ image: CGImage) -> CGImage? {
    let size = CGSize(width: image.width * 2, height: image.height * 2)
    guard
      let context = CGContext(
        data: nil, width: Int(size.width), height: Int(size.height), bitsPerComponent: 8,
        bytesPerRow: 0, space: CGColorSpace(name: CGColorSpace.sRGB)!,
        bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)
    else { return nil }
    context.interpolationQuality = .high
    context.draw(image, in: CGRect(origin: .zero, size: size))
    return context.makeImage()
  }

  /// 读一个图片文件来识字（访达右键「拷贝图中文字」，2026-11-17）：按照片里记的方向转正（手机竖着拍的照片原始像素是横的，
  /// 不转 Vision 认不出竖排的字），长边最多 maxSide（4096 认字够用；8192 一张就要解成约 268 MB，评审）；读不了是 nil。
  /// 解码在主线程外（mac-native §3 第 1 类：缩略图）
  @concurrent static func image(at url: URL, maxSide: Int = 4096) async -> CGImage? {
    guard let source = CGImageSourceCreateWithURL(url as CFURL, nil) else { return nil }
    let options: [CFString: Any] = [
      kCGImageSourceCreateThumbnailFromImageAlways: true,
      kCGImageSourceCreateThumbnailWithTransform: true,
      kCGImageSourceThumbnailMaxPixelSize: maxSide,
      kCGImageSourceShouldCacheImmediately: true,
    ]
    return CGImageSourceCreateThumbnailAtIndex(source, 0, options as CFDictionary)
  }

  /// 二维码 / 条码的内容（有几个返回几个，重复的去掉）。识字时有码优先用码
  @concurrent static func barcodes(in image: CGImage) async -> [String] {
    (try? await barcodePayloads(in: image)) ?? []
  }

  /// 垫白底的一份；本来就不透明的是 nil。透明底的二维码 PNG（黑块、背景透明，生成器常导出这种）直接认是 0 个，
  /// 垫了白底才认得出（访达右键「识别二维码」没认到时再试一次，issue #109）
  @concurrent static func onWhite(_ image: CGImage) async -> CGImage? {
    guard ![.none, .noneSkipFirst, .noneSkipLast].contains(image.alphaInfo),
      let context = CGContext(
        data: nil, width: image.width, height: image.height, bitsPerComponent: 8, bytesPerRow: 0,
        space: CGColorSpace(name: CGColorSpace.sRGB)!,
        bitmapInfo: CGImageAlphaInfo.noneSkipLast.rawValue)
    else { return nil }
    let bounds = CGRect(x: 0, y: 0, width: image.width, height: image.height)
    context.setFillColor(gray: 1, alpha: 1)
    context.fill(bounds)
    context.draw(image, in: bounds)
    return context.makeImage()
  }

  private static func barcodePayloads(in image: CGImage) async throws -> [String] {
    enter()
    defer { leave() }
    let observations = try await DetectBarcodesRequest().perform(on: image)
    var seen = Set<String>()
    return observations.compactMap(\.payloadString).filter {
      !$0.isEmpty && seen.insert($0).inserted
    }
  }

  // MARK: 放掉识字模型

  /// 进程内识别的记账（识别在后台线程上跑，所以用锁）：正在识几个、识过之后模型是不是还留着
  private static let inProcess = Mutex((running: 0, loaded: false))

  static func enter() {
    inProcess.withLock {
      $0.running += 1
      $0.loaded = true
    }
  }

  static func leave() {
    inProcess.withLock { $0.running -= 1 }
  }

  /// 空闲时放掉 Vision 留着的识字模型（常驻内存，2026-10-07，PLAN §10）。进程内识过一次，文字检测和各语种识别的模型
  /// 就一直留着，实测常驻约 50 MB；公开接口放不掉（请求、处理器都放手也不还）。这里调 Vision 的**私有接口**
  /// `+[VNSession globalSession]` / `-releaseCachedResources`（用户 2026-10-07 同意）。macOS 15.7 实测：
  /// `RecognizeTextRequest`、`DetectBarcodesRequest` 加载的都归它管；内存探针里（识过两张整屏截图）进程内识字常驻
  /// +57 MB，放掉再 `Memory.relieve()` 回落 56 MB；放掉后第一次识字重新加载，慢 0.2–0.4 s（同冷启动），照常出字。
  /// 调用本身 18–200 ms（识过的图越大越久），所以不在主线程上做。
  /// 接口不在了（系统改了）就什么都不做、返回 false，模型照旧留着，和没有这一步时一样。没识过、正在识时也不放：
  /// 整个过程拿着记账的锁，这期间新来的识别在门口等，不会和它撞上。
  /// 只由空闲回收调（AppDelegate.idleReclaim）；`ScreenshotTests.modelReleasesWhenIdleAndReloads` 锁住放得掉、放完还能识
  @concurrent @discardableResult static func releaseModel() async -> Bool {
    inProcess.withLock { state in
      guard state.loaded, state.running == 0,
        let session = NSClassFromString("VNSession") as? NSObject.Type,
        session.responds(to: Selector(("globalSession"))),
        let global = session.perform(Selector(("globalSession")))?.takeUnretainedValue()
          as? NSObject,
        global.responds(to: Selector(("releaseCachedResources")))
      else { return false }
      global.perform(Selector(("releaseCachedResources")))
      state.loaded = false
      return true
    }
  }

  /// 按行框切段（纯函数，配单测）：三种情况断段——① 这一行和上一行的纵向间距大于 1.2 倍中位行高（空了一行、段间距）；
  /// ② 上一行以句末标点结尾、且不到中位行宽的 80%（段落最后一行；但下一行的第一个词放不进上一行剩下的地方时
  /// 是长词挤出来的折行，不断）；③ 这一行以列表记号开头（listMarker：一条一段，
  /// 列表项之间的间距常常不到 1.2 倍行高）；④ 相邻两行估出来的字号差三成以上（标题和下面的小字，differsInSize，
  /// 2026-11-08）；⑤ 一段里是一列短标签就一行一段（splittingLabelColumn，2026-11-08）；⑥ 列表项后面一行的左边界比
  /// 记号还靠左半个字以上（列表后面接着的正文：列表项折行接着往下写的会缩进到正文列，不会缩回去；2026-11-10）。另外往回跳（这一行在上一行
  /// 上面，换栏）、和上一行并排（同一高度的另一块）也断开。ponytail: 正文段落不看缩进和左边界（容易误判列表、代码），
  /// 只有一列短标签时才看对齐；
  /// macOS 26 的 RecognizeDocumentsRequest 直接给段落，有 26 测试机再换
  static func paragraphs(_ lines: [Line]) -> [[String]] {
    groups(lines).map { $0.map(\.text) }
  }

  /// 按段分组的行本身（切段规则见 paragraphs，括号里的判断都在下面）：截图翻译的原位覆盖要每段的行框，
  /// 只留文字的话位置就没了
  static func groups(_ lines: [Line]) -> [[Line]] {
    guard !lines.isEmpty else { return [] }
    let heights = lines.map(\.box.height).sorted()
    let widths = lines.map(\.box.width).sorted()
    let rights = lines.map(\.box.maxX).sorted()
    let lineHeight = heights[heights.count / 2]
    let lineWidth = widths[widths.count / 2]
    let lineRight = rights[rights.count / 2]
    var result: [[Line]] = []
    var previous: Line?
    // 这一段是列表项时，记号的左边界和往左缩回多少算出了这一项（半个字宽）
    var item: (left: CGFloat, slack: CGFloat)?
    for line in lines {
      if let previous {
        let gap = previous.box.minY - line.box.maxY
        let endsSentence = previous.text.last.map { "。！？.!?".contains($0) } ?? false
        // 句末短行：上一行剩下的地方连下一行的第一个词都放得下，才是段落结尾；放不下说明是被长词挤断的
        // （「…Copilot cloud agent.」后面跟着一整行长的 `total_merged_no_human_change_request_after_review`，
        // 2026-11-06）。下一行没有拉丁词（中日文随便哪个字都能断行）时照旧按短行算
        let room = lineRight - previous.box.maxX
        let wrapped = line.words.first.map { $0.box.width > room } ?? false
        // 短标签可能紧贴下一段的右上角（New + 正文）；只看行距会把它接成正文首词。
        // 两行横向至少覆盖较窄那行的一半才允许接段，居中标题、列表缩进和普通折行仍有充分重叠。
        let overlap = max(
          0, min(previous.box.maxX, line.box.maxX) - max(previous.box.minX, line.box.minX))
        let narrow = min(previous.box.width, line.box.width)
        let breaks =
          gap > 1.2 * lineHeight || gap < -0.5 * lineHeight
          || (narrow > 0 && overlap < narrow * 0.5)
          || (endsSentence && previous.box.width < 0.8 * lineWidth && !wrapped)
          || listMarker(line.text) != nil || differsInSize(previous, line)
          || item.map { line.box.minX < $0.left - $0.slack } == true
        if breaks {
          result.append([])
          item = nil
        }
      } else {
        result.append([])
      }
      if result[result.count - 1].isEmpty, listMarker(line.text) != nil {
        item = (line.box.minX, max(0.005, 0.5 * (emSize(line)?.size ?? 0)))
      }
      result[result.count - 1].append(line)
      previous = line
    }
    return result.flatMap(splittingLabelColumn)
  }

  /// 一行字按「宽 ÷ 字数」估的字号（归一化的横向单位）和这行主要是不是中日韩的字。Vision 的行框高度上下浮动能差到
  /// 1.45 倍（便签墙里同一字号的「…适合做下期封 / 面」），不能拿来比字号；宽度和字数成比例，稳得多。字宽按系统字体
  /// 大约估：汉字 1、空格 0.3、i l j t f r I 和标点 0.3、m w M W 0.85、别的大写 0.65、别的 0.53（一律按 0.55 的话
  /// i、l 多的英文行估小了，评审实测会被拆开）。不到 2 个字宽的行估不准，nil
  private static func emSize(_ line: Line) -> (size: CGFloat, cjk: Bool)? {
    var units: CGFloat = 0
    var cjk: CGFloat = 0
    for scalar in line.text.unicodeScalars {
      let width: CGFloat =
        if scalar.value >= 0x2E80 {
          1
        } else if scalar.properties.isWhitespace
          || "iljtfrI.,:;!'|()[]".unicodeScalars.contains(scalar)
        { 0.3 } else if "mwMW".unicodeScalars.contains(scalar) {
          0.85
        } else if scalar.properties.isUppercase { 0.65 } else { 0.53 }
      units += width
      if scalar.value >= 0x2E80 { cjk += width }
    }
    return units >= 2 ? (line.box.width / units, cjk * 2 >= units) : nil
  }

  /// 标题和下面的小字（2026-11-08 拍板 F3）：相邻两行按宽 ÷ 字数估出来的字号差三成以上，而且字号大的那行框也确实高一些
  /// （行框高度单独不可信，但方向得对上：宽度随手给的、字数和宽度对不上的行不会因为估错被拆开）。
  /// 只比同一种字的两行（中文行比中文行、西文行比西文行）：中西文的字宽估算各有偏差，混着比容易估错。
  /// 字号大的那行比另一行往左多出一个字以上的不拆：那是行前粘着图标字（侧栏的「8关于」，宽度多出一截、字号估大了四成；
  /// 框也高 8%，和设置页标题「通用」比下面那行小字高的一样，靠高度分不开）
  private static func differsInSize(_ a: Line, _ b: Line) -> Bool {
    guard let x = emSize(a), let y = emSize(b), x.cjk == y.cjk, x.size > 0, y.size > 0 else {
      return false
    }
    let (big, small) = x.size > y.size ? (a, b) : (b, a)
    return max(x.size, y.size) > 1.3 * min(x.size, y.size)
      && big.box.height > 1.05 * small.box.height
      && small.box.minX - big.box.minX <= 0.8 * min(x.size, y.size)
  }

  /// 一列一行一个的短标签（侧栏、列表、一排按钮；2026-11-08 拍板 F2）：一段里三行以上、每行都短（按字数：汉字算 2、
  /// 别的算 1，不超过 24）、左边 / 右边 / 中线对齐（至多四分之一的行例外）、宽窄差得多（除最后一行外最宽的超过最窄的一半以上——窄栏里折行的
  /// 一段话除了最后一行几乎一样宽）、没有一行接着上一行往下说（上一行逗号顿号这类结尾、下一行小写字母开头），就一行一段。
  /// 两两比行距、比宽度分不开：行距宽的窄栏正文和侧栏的行间空白一样大（评审实测）
  private static func splittingLabelColumn(_ group: [Line]) -> [[Line]] {
    guard group.count >= 3 else { return [group] }
    func isShort(_ text: String) -> Bool {
      text.unicodeScalars.reduce(0) { $0 + ($1.value >= 0x2E80 ? 2 : 1) } <= 24
    }
    guard group.allSatisfy({ isShort($0.text) }) else { return [group] }
    let boxes = group.map(\.box)
    let tolerance = max(0.01, 0.1 * (boxes.map(\.width).min() ?? 0))
    // 对齐的那条边；至多四分之一的行例外（至少允许一行）：图标被认成字粘在行前面（「涼通用」「合状态屏」「0程序坞预览」）
    // 时那几行的左边界歪了
    func alignedEdge(_ edge: (CGRect) -> CGFloat) -> CGFloat? {
      let values = boxes.map(edge).sorted()
      let spare = max(1, values.count / 4)
      let span = values.count - spare
      return (0...spare).first { values[$0 + span - 1] - values[$0] <= tolerance }.map {
        values[$0]
      }
    }
    let left = alignedEdge(\.minX)
    guard left != nil || alignedEdge(\.maxX) != nil || alignedEdge(\.midX) != nil else {
      return [group]
    }
    let widths = group.dropLast().map(\.box.width)
    guard let widest = widths.max(), let thinnest = widths.min(), widest > 1.5 * thinnest else {
      return [group]
    }
    for (previous, line) in zip(group, group.dropFirst()) {
      if let last = previous.text.last, "，、,;；：:-—–".contains(last) { return [group] }
      if let first = line.text.first, first.isLowercase { return [group] }
    }
    return group.map { line in
      guard let left else { return [line] }
      return [trimmingIcon(line, edge: left, tolerance: tolerance)]
    }
  }

  /// 左对齐的一列标签里左边界往左歪出去约一个字（估出的字宽的 0.8 倍以上）的行：歪出去的那个「字」是行前的图标
  /// （「合状态屏」「0程序坞预览」），去掉它、框收到对齐的那条边——不然截图翻译把它当字翻、连图标一起擦掉，
  /// 识字的结果里也多一个乱字
  private static func trimmingIcon(_ line: Line, edge: CGFloat, tolerance: CGFloat) -> Line {
    let offset = edge - line.box.minX
    let rest = line.text.dropFirst().drop(while: \.isWhitespace)
    guard offset > tolerance, !rest.isEmpty, let em = emSize(line), offset >= 0.8 * em.size else {
      return line
    }
    return Line(
      text: String(rest),
      box: CGRect(
        x: edge, y: line.box.minY, width: line.box.maxX - edge, height: line.box.height),
      words: line.words.filter { $0.box.midX >= edge })
  }

  /// 识别结果写成文字：joined = 段内的行接起来、段间用 separator（识字「接起来」开着时 \n，截图翻译 \n\n）；
  /// 不接时一行一行原样（\n）
  static func text(_ lines: [Line], joined: Bool, separator: String = "\n") -> String {
    guard joined else { return lines.map(\.text).joined(separator: "\n") }
    return paragraphs(lines).map { joinLine($0) }.joined(separator: separator)
  }

  // MARK: 代码和终端（2026-12-30）

  /// 截图识字认出来的是代码或终端输出时：不管「接起来」开没开都一行一行，照行框的左边界把缩进补回来、照行距留出空行
  /// （Vision 只给每行的字，行首的空格全没了；实况文本还会把几行代码接成一行）。不是代码给 nil，照原来的规则。
  /// 缩进按等宽字算：左边界差几个字宽就补几个空格，凑成双数（识字框会歪一点，常见的缩进是 2、4、8）。
  /// ponytail: 同一行左右有两块（并排的两栏、隔得远的行尾注释）时只保住换行、不补缩进；整行只有一个「}」的 Vision 认不出来，
  /// 那里会空一行
  static func codeText(_ lines: [Line]) -> String? {
    guard looksLikeCode(lines.map(\.text)) else { return nil }
    let texts = lines.map { $0.text.trimmingCharacters(in: .whitespaces) }
    guard lines.count > 1 else { return texts.first }  // 只有一行「$ 命令」：没有行距可算
    let pairs = zip(lines, lines.dropFirst())
    let steps = pairs.map { $0.box.midY - $1.box.midY }
    guard zip(pairs, steps).allSatisfy({ $1 > 0.5 * max($0.0.box.height, $0.1.box.height) }) else {
      return texts.joined(separator: "\n")
    }
    // 字宽：纯 ASCII 的行各估一个（宽 ÷ 字数）取偏大的——识字会多认出空格，估出来只会偏小
    let widths = lines.filter { $0.text.count >= 4 && $0.text.allSatisfy(\.isASCII) }
      .map { $0.box.width / CGFloat($0.text.count) }.sorted()
    // 行号自己成一行的不算左边界
    let left = lines.filter { !$0.text.allSatisfy(\.isNumber) }.map(\.box.minX).min() ?? 0
    let pitch = steps.sorted()[(steps.count - 1) / 2]
    return lines.indices.map { index in
      let columns =
        widths.isEmpty ? 0 : (lines[index].box.minX - left) / widths[widths.count * 3 / 4]
      let indent = max(0, 2 * Int((columns / 2).rounded()))
      let blank = index > 0 && steps[index - 1] > 1.6 * pitch ? "\n" : ""
      return blank + String(repeating: " ", count: indent) + texts[index]
    }.joined(separator: "\n")
  }

  /// 这几行是不是代码或终端输出（纯函数，配单测）：像代码的至少 3 行、占一半以上；或者第一行就是「$ 命令」这样的提示符
  static func looksLikeCode(_ texts: [String]) -> Bool {
    let lines = texts.map { $0.trimmingCharacters(in: .whitespaces) }.filter { !$0.isEmpty }
    func matches(_ pattern: NSRegularExpression, _ line: String) -> Bool {
      pattern.firstMatch(in: line, range: NSRange(line.startIndex..., in: line)) != nil
    }
    if let first = lines.first, matches(prompt, first) { return true }
    let count = lines.count { matches(codeSigns, $0) }
    return count >= 3 && count * 2 >= lines.count
  }

  /// 截图翻译盖回时哪几行是代码（不翻，2026-12-30；纯函数，配单测）。注释不算：注释里是人话，要翻。
  /// 只靠行尾一个分号认出来的，三个词以内才算（合同条款、列举也用分号收尾）
  static func isCodeLine(_ text: String) -> Bool {
    let line = text.trimmingCharacters(in: .whitespaces)
    let range = NSRange(line.startIndex..., in: line)
    guard comment.firstMatch(in: line, range: range) == nil,
      codeSigns.firstMatch(in: line, range: range) != nil
    else { return isCommand(line) }
    guard line.hasSuffix(";"), !line.contains(where: { "=(){}[]<>_\"'.:".contains($0) }) else {
      return true
    }
    return line.split(separator: " ").count <= 3 && !line.contains(where: isCJK)
  }

  /// 「$ 命令」「user@mac ~ % 命令」：一行就认得出来。光一个 % 不算（「% of users」）
  static func isCommand(_ text: String) -> Bool {
    !text.hasPrefix("%")
      && prompt.firstMatch(in: text, range: NSRange(text.startIndex..., in: text)) != nil
  }

  private static let comment = try! NSRegularExpression(pattern: #"^(?://|/\*|\*|<!--|#\s|--\s)"#)

  private static let prompt = try! NSRegularExpression(
    pattern: #"^(?:\S+@\S+.*)?[$%❯]\s+[a-z]"#)

  /// 像代码的一行。用 NSRegularExpression：在主线程上判断，300 行 Swift 的 Regex 要 0.2 秒
  private static let codeSigns = try! NSRegularExpression(
    pattern: [
      #"[{};]$|^[\])}][,;)]*$"#,  // 花括号、分号收尾，单独的右括号
      #"^(?:\w+\s+){0,3}(?:func|function|def|class|struct|enum|interface|fn|impl)\s+\w+"#,
      #"^(?:let|var|const|val)\s+\w+"#,
      #"^(?:if|elif|else|for|while|try|except|finally|with|case|switch)\b.*[:{]$"#,
      #"^(?:return|import|from|package|using|include|require|export)\s+[\w.{*"']+(?:\s+import\s+.+)?;?$"#,
      #"^#(?:include|import|define|!)"#,
      #"^[\w.$\[\]]+(?:\s*:\s*\w+)?\s*(?:[+\-*/|]?=|:=)\s*[^=\s]"#,  // 赋值、.env
      #"^["“][^"“”]+["”]\s*:\s*\S"#,  // JSON 的键
      #"^</?[a-zA-Z][\w\-]*(?:\s[^<>]*)?/?>"#,  // HTML 标签
      #"\w\.\w+\s?\(|\w\([^()]*\)[;,]?$"#,  // 调用
      #"^(?://|/\*|<!--)"#,
    ].joined(separator: "|"))

  /// 纯文本的「把同一段里的换行接起来」（翻译前的预处理）：空行分段（段间换成 paragraphSeparator），
  /// 段内的行按 joinLine 接起来。纯函数，配单测
  static func joiningLines(_ text: String, paragraphSeparator: String = "\n") -> String {
    // 先统一换行：Swift 的正则把 \r\n 当一个字，认不出 \r\n\r\n、\r\r 是空行，几段会并成一段（对标排查 translate-A7）
    text.replacing("\r\n", with: "\n").replacing("\r", with: "\n")
      .split(separator: /\n[ \t]*\n\s*/)
      .map { joinLine($0.split(whereSeparator: \.isNewline)) }
      .filter { !$0.isEmpty }
      .joined(separator: paragraphSeparator)
  }

  /// 同一段里的行接成一行：中日文字之间直接连，其它加一个空格。行尾是紧跟字母的连字符时不加空格：下一行小写开头
  /// 是断开的单词（exam-/ple → example），去掉连字符；大写开头是复合词（State-/Of-the-art），连字符留着
  static func joinLine<S: StringProtocol>(_ lines: [S]) -> String {
    lines.reduce(into: "") { joined, line in
      let line = line.trimmingCharacters(in: .whitespaces)
      guard let last = joined.last, let first = line.first else {
        joined += line
        return
      }
      if last == "-", joined.dropLast().last?.isLetter == true {
        if first.isLowercase { joined.removeLast() }
      } else if !(isCJK(last) || isCJK(first)) {
        joined += " "
      }
      joined += line
    }
  }

  /// 汉字、假名、中日文标点和全角符号（韩文词之间本来就有空格，不算）
  private static func isCJK(_ character: Character) -> Bool {
    character.unicodeScalars.contains {
      switch $0.value {
      case 0x3000...0x30FF, 0x3400...0x4DBF, 0x4E00...0x9FFF, 0xF900...0xFAFF, 0xFF00...0xFFEF: true
      default: false
      }
    }
  }

  // MARK: 本次运行的前台识字模型（不同于按系统版本编译的磁盘缓存）

  /// 关掉「空闲时释放识字模型」时的预热（PR #39，AppDelegate.warmRecognitionIfKept）：真实请求（AppDelegate.recognizing、
  /// 一键打码）先 `beginUse()`，预热正在跑就等它、还没跑就以后也不跑
  @MainActor static let foreground = ForegroundSession()

  @MainActor final class ForegroundSession {
    private var claimed = false
    private var warming: Task<Void, Never>?

    /// 预热和真实请求谁先到谁加载。空闲回收不重置：放掉后等真实请求，不因偏好通知而重新加载。
    func warmIfUnused(_ work: @escaping @MainActor () async -> Void) {
      guard !claimed else { return }
      claimed = true
      warming = Task(priority: .utility) {
        await work()
        warming = nil
      }
    }

    /// 如果合成图正在识，让真实请求异步等它；反之不补跑合成图。
    func beginUse() -> Task<Void, Never>? {
      claimed = true
      return warming
    }
  }

  /// 和截图识字一样，先找码再识字；只用内存里的合成图，不碰屏幕和剪贴板。
  @concurrent static func warmForegroundModels() async -> Bool {
    guard let sample = sampleImage() else { return false }
    enter()
    defer { leave() }  // 两种请求之间也不能让空闲回收放掉模型
    guard (try? await barcodePayloads(in: sample)) != nil else { return false }
    return await recognizeLines(in: sample)?.isEmpty == false
  }

  // MARK: 准备识字模型（第一次识字）

  /// 磁盘准备只认自家缓存目录里的戳，不猜 Vision 的私有目录结构。整个缓存被清掉，戳跟着消失；
  /// 系统升级后旧戳的内容也不再匹配。旧版记在偏好里的版本号不算数。
  static let preparationMarker: URL? = {
    guard stamp != nil, let id = Bundle.main.bundleIdentifier, !id.isEmpty,
      let caches = FileManager.default.urls(for: .cachesDirectory, in: .userDomainMask).first
    else { return nil }
    return caches.appending(component: id, directoryHint: .isDirectory).appending(
      component: "ocr-ready", directoryHint: .notDirectory)
  }()

  /// 戳里记三段系统版本号和版号，不用跟着界面语言变的 operatingSystemVersionString。
  static let systemVersion: String? = {
    let version = ProcessInfo.processInfo.operatingSystemVersion
    guard
      let build = NSDictionary(contentsOfFile: "/System/Library/CoreServices/SystemVersion.plist")?[
        "ProductBuildVersion"] as? String, !build.isEmpty
    else { return nil }
    return "\(version.majorVersion).\(version.minorVersion).\(version.patchVersion) (\(build))"
  }()

  private static let stamp = systemVersion.map { Data($0.utf8) }

  static func isPrepared(marker: URL? = preparationMarker) -> Bool {
    guard let stamp, let marker, marker.isFileURL,
      let attrs = try? FileManager.default.attributesOfItem(atPath: marker.path),
      attrs[.type] as? FileAttributeType == .typeRegular, attrs[.size] as? Int == stamp.count
    else { return false }
    return (try? Data(contentsOf: marker)) == stamp
  }

  /// 编译最多等这么久，到点杀掉，下次启动再来（本机忙的时候冷的也就一分来钟）
  static let prepareTimeout = Duration.seconds(300)

  @MainActor private static var preparing: [URL: Task<Bool, Never>] = [:]

  /// 同一个戳同时只起一个子进程。默认不在单测宿主里写用户的缓存；传临时戳可以验整条路径。
  @MainActor @discardableResult static func prepare(marker: URL? = preparationMarker) async -> Bool
  {
    await prepare(marker: marker, compile: compileInHelper)
  }

  @MainActor @discardableResult static func prepare(
    marker: URL?, compile: @escaping @MainActor () async -> Bool
  ) async -> Bool {
    guard let marker, marker.isFileURL else { return false }
    if isPrepared(marker: marker) { return true }
    if marker == preparationMarker,
      ProcessInfo.processInfo.environment["XCTestConfigurationFilePath"] != nil
    {
      return false
    }
    if let task = preparing[marker] { return await task.value }
    let task = Task {
      defer { preparing[marker] = nil }
      return await publishAfterCompilation(marker: marker, compile: compile)
    }
    preparing[marker] = task
    return await task.value
  }

  @MainActor private static func publishAfterCompilation(
    marker: URL, compile: @MainActor () async -> Bool
  ) async -> Bool {
    guard let stamp else { return false }
    let directory = marker.deletingLastPathComponent()
    let pending = directory.appending(component: "ocr-preparing-\(UUID().uuidString)")
    do {
      try FileManager.default.createDirectory(at: directory, withIntermediateDirectories: true)
      try stamp.write(to: pending, options: .withoutOverwriting)
    } catch { return false }
    defer { try? FileManager.default.removeItem(at: pending) }

    guard await compile() else { return false }
    // 只把起子进程前留下的临时戳改名。即使原目录被清空、同路径重建，新目录也没有这次的戳。
    // 两端都相对于同一个打开的目录：改名那一刻目录被换掉，也不会把旧戳移进新目录。
    let fd = open(directory.path, O_RDONLY | O_DIRECTORY | O_NOFOLLOW | O_CLOEXEC)
    guard fd >= 0 else { return false }
    defer { close(fd) }
    return renameat(fd, pending.lastPathComponent, fd, marker.lastPathComponent) == 0
  }

  @MainActor private static func compileInHelper() async -> Bool {
    guard let executable = Bundle.main.executablePath else { return false }
    let result = try? await Subprocess.run(
      executable, [prepareFlag],
      environment: helperEnvironment(ProcessInfo.processInfo.environment),
      timeout: prepareTimeout, quality: .utility)
    if result?.status == 0 { return true }
    Log.clipboard.error("准备识字模型没成（状态 \(result?.status ?? -1)）")
    return false
  }

  /// 两种准备共用白底黑字的小图。空白图只能加载文字检测，不能加载识字的模型。
  private static func sampleImage() -> CGImage? {
    guard
      let context = CGContext(
        data: nil, width: 240, height: 80, bitsPerComponent: 8, bytesPerRow: 0,
        space: CGColorSpaceCreateDeviceGray(), bitmapInfo: CGImageAlphaInfo.none.rawValue)
    else { return nil }
    context.setFillColor(gray: 1, alpha: 1)
    context.fill(CGRect(x: 0, y: 0, width: 240, height: 80))
    let font = CTFontCreateWithName("Helvetica" as CFString, 40, nil)
    let line = CTLineCreateWithAttributedString(
      NSAttributedString(
        string: "Kitty",
        attributes: [
          NSAttributedString.Key(kCTFontAttributeName as String): font,
          NSAttributedString.Key(kCTForegroundColorAttributeName as String): CGColor(
            gray: 0, alpha: 1),
        ]))
    context.textPosition = CGPoint(x: 20, y: 24)
    CTLineDraw(line, context)
    return context.makeImage()
  }

  // MARK: 子进程识字（剪贴板后台识字）

  /// 子进程就是本 App 的可执行文件带这个参数再起一次：`<可执行文件> --ocr <图片路径>`（入口在 KittyToolsApp.swift 的 Main）
  static let helperFlag = "--ocr"
  /// 编译磁盘缓存：子进程在内存里生成样图，不接受路径。
  static let prepareFlag = "--prepare-ocr"
  /// 子进程最多跑这么久，到点杀掉、退回进程内识（整屏截图实测一两秒；长截图慢一些）。和准备一样长：磁盘快满时系统的紧急清理
  /// 会删掉编好的模型（2026-11-26 实测几分钟一次，标记还在、prepare 看不出），子进程要先现场重编：一个 30–45 s，
  /// 和另一个进程同时编时 64 s——原来的 60 s 在编到一半时把它杀掉，退回进程内又编一遍，模型还留在了主进程里
  static let helperTimeout = prepareTimeout

  /// 这次启动是不是子进程识字
  enum Launch: Equatable {
    case recognize(URL)
    case prepare
    /// 子进程参数不对：报错退出，别当成正常启动
    case usage
  }

  /// 看命令行（纯函数）：只在第一个参数是自家的子进程参数时分流。
  static func launch(_ arguments: [String]) -> Launch? {
    if arguments.dropFirst().first == prepareFlag {
      return arguments.count == 2 ? .prepare : .usage
    }
    guard arguments.dropFirst().first == helperFlag else { return nil }
    guard arguments.count == 3, !arguments[2].isEmpty else { return .usage }
    return .recognize(URL(filePath: arguments[2]))
  }

  /// 子进程里跑的：识字，结果写标准输出。退出码 0 = 识出来了（图里没有文字时文字为空），1 = 识别失败，
  /// 2 = 图片不在肯识的那几处（helperRoots；这时标准输出什么都不写）
  @concurrent static func runHelper(_ image: URL) async -> Int32 {
    guard let path = helperPath(image, roots: helperRoots) else { return 2 }
    guard let data = readWithoutLinks(path), let text = try? await text(in: data) else { return 1 }
    FileHandle.standardOutput.write(Data(encode(text).utf8))
    return 0
  }

  /// 子进程模式的参数是信任边界：别的进程可以拿本 App 的可执行文件带 --ocr 起一个（让它自己当责任进程），借本 App 的
  /// 「完全磁盘访问权限」、桌面 / 文稿 / 下载的文件夹授权去读它自己读不到的图，从标准输出拿图里的字。所以只肯识这几处的文件：
  /// 本 App 数据目录的 images（剪贴板的图，算法同 AppDelegate）、shots（截图历史的原图，第七轮体检 N2：历史里补图里的字
  /// 也走这个子进程）和当前用户的临时目录（单测、探针的合成图在那里；它不受隐私保护）。两个数据目录里都是本 App 自己存的图。
  /// 这里给的是真实路径的前缀
  static var helperRoots: [String] {
    let support = URL.applicationSupportDirectory
    let identifier = Bundle.main.bundleIdentifier ?? "com.yy.kitty-tools.native"
    let temporary = FileManager.default.temporaryDirectory
    let home = support.deletingLastPathComponent().deletingLastPathComponent()
    return [
      helperRoot(anchor: home, support.pathComponents.suffix(2) + [identifier, "images"]),
      helperRoot(anchor: home, support.pathComponents.suffix(2) + [identifier, "shots"]),
      helperRoot(anchor: temporary.deletingLastPathComponent(), [temporary.lastPathComponent]),
    ].compactMap { $0 }
  }

  /// 一处肯识的目录的真实路径前缀：anchor（用户换不掉的那一层：家目录、临时目录的上一层）解析符号链接，后面几层按字面接上。
  /// 后面这几层用户自己就能改：谁被换成了指向别处的符号链接，里面文件的真实路径就对不上这个前缀，不认
  /// （所以不能把整个目录解析完再比——把 images 换成指向「文稿」的软链就绕过去了）
  static func helperRoot(anchor: URL, _ components: [String]) -> String? {
    guard let base = realPath(anchor) else { return nil }
    return ([base == "/" ? "" : base] + components).joined(separator: "/")
  }

  /// 图片的真实路径（符号链接、`..` 都解析掉）落在 roots 某一处里面才给，否则 nil（不存在的文件也是 nil）
  static func helperPath(_ image: URL, roots: [String]) -> String? {
    guard let path = realPath(image), roots.contains(where: { path.hasPrefix($0 + "/") }) else {
      return nil
    }
    return path
  }

  /// 真实路径；文件不存在是 nil。两步都要：canonicalPath 不跟最后一层的符号链接（文件本身是软链时给的是软链自己），
  /// resolvingSymlinksInPath 会跟，但它把 /private/var 写成 /var，再过一遍 canonicalPath 才是统一的写法
  private static func realPath(_ url: URL) -> String? {
    try? url.resolvingSymlinksInPath().resourceValues(forKeys: [.canonicalPathKey]).canonicalPath
  }

  /// 按真实路径读文件，路径上哪一层是符号链接都打不开（O_NOFOLLOW_ANY）：检查完到打开之间被人换成软链也读不到别处去。
  /// 读进内存再识，不让 Vision 按路径重新打开
  private static func readWithoutLinks(_ path: String) -> Data? {
    let descriptor = open(path, O_RDONLY | O_NOFOLLOW_ANY)
    guard descriptor >= 0 else { return nil }
    return try? FileHandle(fileDescriptor: descriptor, closeOnDealloc: true).readToEnd()
  }

  /// 子进程的输出：一行头「kitty-ocr <文字的 UTF-8 字节数>」，换行后是文字（已按 maxCharacters 截过）
  static func encode(_ text: String) -> String { "kitty-ocr \(text.utf8.count)\n\(text)" }

  /// 解析子进程的输出：找不到头、字节数对不上（被截断）都是 nil。头前面允许有别的行——Vision 自己会往标准输出写诊断
  /// （实测识别失败时写一行「VTEST: error…」），所以从每一行的开头找头，后面剩下的字节数正好对得上才算
  static func decode(_ output: String) -> String? {
    var rest = output[...]
    while true {
      if rest.hasPrefix("kitty-ocr "), let newline = rest.firstIndex(of: "\n"),
        let count = Int(rest[..<newline].dropFirst("kitty-ocr ".count))
      {
        let text = rest[rest.index(after: newline)...]
        if text.utf8.count == count { return String(text) }
      }
      guard let next = rest.firstIndex(of: "\n") else { return nil }
      rest = rest[rest.index(after: next)...]
    }
  }

  /// 给子进程的环境变量：只带这几样。别把本进程的 DYLD_* 之类带过去——单测宿主的环境里有测试注入，
  /// 子进程是同一个可执行文件，带着它会跟着去加载测试
  static func helperEnvironment(_ environment: [String: String]) -> [String: String] {
    let kept: Set = ["HOME", "USER", "LOGNAME", "TMPDIR", "PATH", "__CF_USER_TEXT_ENCODING"]
    return environment.filter { kept.contains($0.key) }
  }

  /// 剪贴板后台识字：起一个子进程识、识完就退，本进程不加载识字模型。返回值同 recognizeText（失败 nil、没有文字 ""）。
  /// 图片文件不在直接算失败，不起子进程；子进程起不来、超时、非零退出、输出对不上时退回进程内识一次（功能不能丢），记一条日志。
  /// fallback 给 false 时不退回、算失败（截图历史补字，第七轮体检 N2 评审：长截图在主进程里识峰值几百 MB、模型留在主进程）。
  /// executable 只给单测换（默认是本 App 自己）
  static func recognizeTextInHelper(
    in url: URL, executable: String? = Bundle.main.executablePath, fallback: Bool = true
  ) async -> String? {
    guard FileManager.default.fileExists(atPath: url.path) else { return nil }
    // 模型还没编好时先等它，免得这一个子进程自己去编（编好后被系统清掉的那种看不出，靠 helperTimeout 等得够长）
    await prepare()
    let result: Subprocess.Result? =
      if let executable {
        try? await Subprocess.run(
          executable, [helperFlag, url.path], captures: true,
          environment: helperEnvironment(ProcessInfo.processInfo.environment),
          timeout: helperTimeout, quality: .utility)
      } else {
        nil
      }
    if let result, result.status == 0, let text = decode(result.output) { return text }
    // 状态：-1 = 没起来；15 = 超时被杀；1 = 子进程里识别失败；0 = 输出对不上
    guard fallback else {
      Log.clipboard.error("子进程识字没成（状态 \(result?.status ?? -1)）")
      return nil
    }
    Log.clipboard.error("子进程识字没成（状态 \(result?.status ?? -1)），退回进程内识一次")
    return await recognizeText(in: url)
  }
}
