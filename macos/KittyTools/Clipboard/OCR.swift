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
    guard let observations = try? await request().perform(on: url) else { return nil }
    return String(join(observations).prefix(maxCharacters))
  }

  /// 截图翻译、识字：带行框的一行行（Vision 顺序，左右分栏时先左栏后右栏；同一行被拆开的碎块已经接回去，见 mergingRows）；
  /// 识别失败 nil、没有文字 []
  /// droppingIcons：截图翻译原位覆盖模式——优先用轻量 CoreML DBNet 检测精准文本框再交给 Vision 认字，
  /// 模型不可用时退回纯 Vision 并去掉图标误认单字、按大空隙拆分。
  @concurrent static func recognizeLines(in image: CGImage, droppingIcons: Bool = false) async
    -> [Line]?
  {
    enter()
    defer { leave() }
    if droppingIcons, let detected = await recognizeWithDetector(in: image) {
      return detected
    }
    guard let observations = try? await request().perform(on: image) else { return nil }
    let size = CGSize(width: image.width, height: image.height)
    let lines = observations.flatMap { observation -> [Line] in
      guard let candidate = observation.topCandidates(1).first else { return [] }
      let text = candidate.string.trimmingCharacters(in: .whitespaces)
      guard !text.isEmpty else { return [] }
      // 截图原位覆盖兜底路径：先把同一行里被 Vision 粘在一起的横向菜单/多列短标签按大空隙拆开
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
    // 去图标要在接回同一行的碎块之前：不然图标先并进旁边的字里
    return mergingRows(
      droppingIcons ? droppingIconLines(lines, imageSize: size) : lines, imageSize: size)
  }

  /// 路线 B（极速版）：1 次 DBNet 检测（~8 ms）+ 1 次整图 Vision 认字（~200 ms）。
  /// 1 对 1 匹配上的文字块直接复用整图 Vision 的识别结果（0 次额外调用）；
  /// 只有被 Vision 粘连成一整行的水平菜单等极少数块（1 条 Vision 行覆盖多个 DBNet 框）才串行按小框补认，
  /// 彻底避免并发多次调用 Vision 触发系统内部锁竞争导致卡顿数十秒。
  private static func recognizeWithDetector(in image: CGImage) async -> [Line]? {
    guard let boxes = TextBoxDetector.detect(in: image) else { return nil }
    if boxes.isEmpty { return [] }
    guard boxes.count <= 160 else { return nil }

    guard let observations = try? await request().perform(on: image) else { return nil }
    let imgW = CGFloat(image.width)
    let imgH = CGFloat(image.height)
    let visionLines: [Line] = observations.compactMap { obs in
      guard let candidate = obs.topCandidates(1).first else { return nil }
      let text = candidate.string.trimmingCharacters(in: .whitespaces)
      guard !text.isEmpty else { return nil }
      let words = candidate.string.matches(of: wordPattern).compactMap { match -> Word? in
        guard let box = candidate.boundingBox(for: match.range)?.boundingBox.cgRect else {
          return nil
        }
        return Word(text: String(match.output), box: box)
      }
      return Line(text: text, box: obs.boundingBox.cgRect, words: words)
    }

    // 把每个 DBNet 框映射到与其重叠面积最大的 Vision 行，再把落在同一条 Vision 行上、
    // 彼此横向间隙很小（< 1.8 倍行高）的 DBNet 碎片框合并回来——避免 4K 缩放后把单个词或按钮
    // （如 `Select repositories` / `Updated: Last month`）切碎成两半导致半截英文残留。
    var visionToDet: [Int: [CGRect]] = [:]
    for dBox in boxes {
      var bestV: Int?
      var bestOverlap: CGFloat = 0
      for (vIdx, vLine) in visionLines.enumerated() {
        let inter = dBox.intersection(vLine.box)
        guard !inter.isNull else { continue }
        let overlapY = inter.height / max(0.0001, min(dBox.height, vLine.box.height))
        guard overlapY >= 0.45 else { continue }
        let area = inter.width * inter.height
        if area > bestOverlap {
          bestOverlap = area
          bestV = vIdx
        }
      }
      if let bestV {
        visionToDet[bestV, default: []].append(dBox)
      }
    }

    var result: [Line] = []
    result.reserveCapacity(visionLines.count + 8)
    var cropCount = 0
    let maxCrops = 20

    for (vIdx, vLine) in visionLines.enumerated() {
      guard let rawDets = visionToDet[vIdx], !rawDets.isEmpty else {
        // DBNet 未覆盖但整图 Vision 认出的极小字（如 `Awaiting approval`）：只要含有效字母就保留
        if vLine.text.count >= 2,
          vLine.text.unicodeScalars.contains(where: { CharacterSet.letters.contains($0) })
        {
          result.append(trimTrailingDropdownSymbol(vLine))
        }
        continue
      }
      // 合并同一 Vision 行内相邻较近的 DBNet 碎片框；只有真正相隔 >= 1.8 倍行高的多块（如横排菜单）才保持分开
      let sorted = rawDets.sorted { $0.minX < $1.minX }
      var merged: [CGRect] = []
      for box in sorted {
        if let last = merged.last {
          let gapPx = (box.minX - last.maxX) * imgW
          let hPx = max(last.height, box.height) * imgH
          if gapPx < 1.8 * hPx {
            merged[merged.count - 1] = last.union(box)
            continue
          }
        }
        merged.append(box)
      }

      if merged.count == 1 {
        let dBox = merged[0]
        // 完整复用整图 Vision 文字，避免小图裁剪截断单词；若 Vision 框未向左吃进图标，取并集完整擦除首尾字母
        let safeToUnion = vLine.box.minX >= dBox.minX - dBox.height * 0.45
        let box = safeToUnion ? dBox.union(vLine.box) : dBox
        result.append(
          trimTrailingDropdownSymbol(Line(text: vLine.text, box: box, words: vLine.words)))
      } else {
        // 真正的横排粘连行（例如 `Author ▾ Label ▾ Projects ▾ ...`）：对各独立大间距块串行小图补认
        for dBox in merged {
          if cropCount < maxCrops {
            cropCount += 1
            if let croppedLine = await recognizeSingleBox(dBox, in: image, imgW: imgW, imgH: imgH) {
              result.append(croppedLine)
            }
          }
        }
      }
    }

    // 保留 Vision 原生的分栏阅读顺序（先左栏、再中栏、再右栏/弹窗），不按全图 Y 重排，
    // 避免多栏页面的同栏相邻行被其他栏插队打断、导致弹窗/栏内多行正文无法合并。
    return droppingIconLines(result, imageSize: CGSize(width: imgW, height: imgH))
  }

  /// 清理行尾紧邻的孤立下拉箭头/点号误认（如 `"• Updated: Last month -"` / `"Author •"`），
  /// 避免翻译成多余的破折号 `——` 或覆盖原图小三角。
  private static func trimTrailingDropdownSymbol(_ line: Line) -> Line {
    guard let match = line.text.firstMatch(of: /\s+[•·・\-—–▾▸>°]+$/) else { return line }
    let trimmed = String(line.text[..<match.range.lowerBound]).trimmingCharacters(in: .whitespaces)
    guard !trimmed.isEmpty else { return line }
    let ratio = CGFloat(trimmed.count) / CGFloat(max(1, line.text.count))
    let newBox = CGRect(
      x: line.box.minX, y: line.box.minY,
      width: max(line.box.width * 0.5, line.box.width * ratio), height: line.box.height)
    return Line(text: trimmed, box: newBox, words: line.words)
  }

  private static func recognizeSingleBox(
    _ normBox: CGRect, in image: CGImage, imgW: CGFloat, imgH: CGFloat
  ) async -> Line? {
    // 归一化左下原点 -> CGImage.cropping 使用的像素左上原点
    let pxW = normBox.width * imgW
    let pxH = normBox.height * imgH
    let pxX = normBox.minX * imgW
    let pxTopY = imgH - normBox.maxY * imgH

    let padX = max(1.0, min(pxH * 0.08, 2.0))
    let padY = max(2.0, min(pxH * 0.14, 4.0))
    let cropRect = CGRect(
      x: pxX - padX, y: pxTopY - padY, width: pxW + padX * 2, height: pxH + padY * 2
    )
    .intersection(CGRect(x: 0, y: 0, width: imgW, height: imgH))
    .integral
    guard cropRect.width >= 4, cropRect.height >= 4, let cropped = image.cropping(to: cropRect)
    else { return nil }

    guard let observations = try? await request().perform(on: cropped), !observations.isEmpty
    else { return nil }

    var parts: [String] = []
    var mappedWords: [Word] = []
    for obs in observations {
      guard let candidate = obs.topCandidates(1).first else { continue }
      let s = candidate.string.trimmingCharacters(in: .whitespaces)
      guard !s.isEmpty else { continue }
      parts.append(s)
      for match in candidate.string.matches(of: wordPattern) {
        guard let localBox = candidate.boundingBox(for: match.range)?.boundingBox.cgRect else {
          continue
        }
        // 小图归一化左下坐标 -> 原图归一化左下坐标
        let origMinX = (cropRect.minX + localBox.minX * cropRect.width) / imgW
        let origWidth = (localBox.width * cropRect.width) / imgW
        let cropBottomY = imgH - cropRect.maxY
        let origMinY = (cropBottomY + localBox.minY * cropRect.height) / imgH
        let origHeight = (localBox.height * cropRect.height) / imgH
        mappedWords.append(
          Word(
            text: String(match.output),
            box: CGRect(x: origMinX, y: origMinY, width: origWidth, height: origHeight)))
      }
    }
    var text = joinLine(parts).trimmingCharacters(in: .whitespaces)
    guard !text.isEmpty else { return nil }

    // 清理行尾紧邻的孤立下拉箭头/点号误认（如 `"Author •"` / `"Label -"` / `"Assignee・"`），避免覆盖原图小三角
    var finalBox = normBox
    if let match = text.firstMatch(of: /\s+[•·・\-▾▸>°]$/) {
      let trimmed = String(text[..<match.range.lowerBound]).trimmingCharacters(in: .whitespaces)
      if !trimmed.isEmpty {
        let ratio = CGFloat(trimmed.count) / CGFloat(max(1, text.count))
        text = trimmed
        finalBox = CGRect(
          x: normBox.minX, y: normBox.minY,
          width: max(normBox.width * 0.5, normBox.width * ratio), height: normBox.height)
      }
    }
    return Line(text: text, box: finalBox, words: mappedWords)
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
      // 两侧都有明显空白、或跨越了超过 1.35 倍行高，说明不是正常标点/连接符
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

  /// 一键打码（2026-11-12 拍板 C5）：识字后每一行里要打码的那几段（Redaction.ranges）各自的框（归一化、原点左下，
  /// 同 Vision）；识别失败 nil、没找到 []。按候选文字里的字符范围取框，不按整行
  @concurrent static func redactionBoxes(in image: CGImage) async -> [CGRect]? {
    await foreground.beginUse()?.value
    enter()
    defer { leave() }
    guard let observations = try? await request().perform(on: image) else { return nil }
    return observations.flatMap { observation -> [CGRect] in
      guard let candidate = observation.topCandidates(1).first else { return [] }
      return Redaction.ranges(in: candidate.string).compactMap {
        candidate.boundingBox(for: $0)?.boundingBox.cgRect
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
      let minHeight = min(last.box.height, line.box.height) * imageSize.height
      // 高度差超过 1.35 倍的不是同一句的碎块（比如标签和旁边的小角标数字）
      let compatibleHeight = minHeight > 0 && height <= 1.35 * minHeight
      // 两块之间的横向空隙（像素）：在右边是 line.minX - last.maxX，在左边是 last.minX - line.maxX；
      // 稍微叠在一起（行框的毛边）算挨着，叠得多的不是左右关系
      let rightGap = (line.box.minX - last.box.maxX) * imageSize.width
      let leftGap = (last.box.minX - line.box.maxX) * imageSize.width
      let touches = { (gap: CGFloat) in gap >= -0.5 * height && gap <= 1.2 * height }
      guard sameRow, compatibleHeight, touches(rightGap) || touches(leftGap) else {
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

  private static func enter() {
    inProcess.withLock {
      $0.running += 1
      $0.loaded = true
    }
  }

  private static func leave() {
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
    TextBoxDetector.releaseModel()
    return inProcess.withLock { state in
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
    let variedWidths = (widths.max() ?? 0) > 1.5 * (widths.min() ?? .infinity)
    // 稀疏菜单项（如侧边栏各项长度相近，但每行之间空出超过 0.7 倍行高）同样按独立标签拆开
    let heights = boxes.map(\.height).sorted()
    let medianHeight = heights[heights.count / 2]
    let gaps = zip(group, group.dropFirst()).map { $0.0.box.minY - $0.1.box.maxY }.sorted()
    let sparseMenu = !gaps.isEmpty && gaps[gaps.count / 2] >= 0.7 * medianHeight
    guard variedWidths || sparseMenu else {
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

  /// 纯文本的「把同一段里的换行接起来」（翻译前的预处理）：空行分段（段间换成 paragraphSeparator），
  /// 段内的行按 joinLine 接起来。纯函数，配单测
  static func joiningLines(_ text: String, paragraphSeparator: String = "\n") -> String {
    text.split(separator: /\n[ \t\r]*\n\s*/)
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

  /// 按 Vision 返回的顺序一行一行拼起来（剪贴板图片的识别文字，只拿来搜索）
  private static func join(_ observations: [RecognizedTextObservation]) -> String {
    observations.compactMap {
      $0.topCandidates(1).first?.string.trimmingCharacters(in: .whitespaces)
    }
    .filter { !$0.isEmpty }
    .joined(separator: "\n")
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
  /// 2 = 图片不在肯识的两处（helperRoots；这时标准输出什么都不写）
  @concurrent static func runHelper(_ image: URL) async -> Int32 {
    guard let path = helperPath(image, roots: helperRoots) else { return 2 }
    guard let data = readWithoutLinks(path),
      let observations = try? await request().perform(on: data)
    else { return 1 }
    let text = String(join(observations).prefix(maxCharacters))
    FileHandle.standardOutput.write(Data(encode(text).utf8))
    return 0
  }

  /// 子进程模式的参数是信任边界：别的进程可以拿本 App 的可执行文件带 --ocr 起一个（让它自己当责任进程），借本 App 的
  /// 「完全磁盘访问权限」、桌面 / 文稿 / 下载的文件夹授权去读它自己读不到的图，从标准输出拿图里的字。所以只肯识两处的文件：
  /// 本 App 数据目录的 images（算法同 AppDelegate）和当前用户的临时目录（单测、探针的合成图在那里；它不受隐私保护）。
  /// 这里给的是真实路径的前缀
  static var helperRoots: [String] {
    let support = URL.applicationSupportDirectory
    let identifier = Bundle.main.bundleIdentifier ?? "com.yy.kitty-tools.native"
    let temporary = FileManager.default.temporaryDirectory
    return [
      helperRoot(
        anchor: support.deletingLastPathComponent().deletingLastPathComponent(),
        support.pathComponents.suffix(2) + [identifier, "images"]),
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
  /// executable 只给单测换（默认是本 App 自己）
  static func recognizeTextInHelper(
    in url: URL, executable: String? = Bundle.main.executablePath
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
    Log.clipboard.error("子进程识字没成（状态 \(result?.status ?? -1)），退回进程内识一次")
    return await recognizeText(in: url)
  }
}
