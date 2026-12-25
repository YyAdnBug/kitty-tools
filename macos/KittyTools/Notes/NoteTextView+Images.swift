// 便签正文编辑器里跟图片有关的那一半（第 7 批；主文件 NoteTextView.swift 里的互转四个口子、宽变了的重排、
// 画选中描边和把手都在那边调到这里）。这里管：
// - 命中：这一点上是不是图片、拖动把手在哪、哪张图被选中 / 悬停（描边和把手由文本视图自己画：要能命中、画在字和选区上面）；
// - 拖把手改宽度：**不进系统的鼠标跟踪循环**（父类的 mouseDown 会跟着鼠标走完一整次按下—拖动—松开，单测里调它就卡住等
//   真实的鼠标松开），靠 mouseDragged / mouseUp；「拖了多少 → 新宽度」是纯函数，松手写进正文是可直接调的方法；
//   拖的时候只改显示（cell 上临时的宽度 + 重排那一行），松手才写进正文（一步撤销），Esc 取消回原样；
// - 插图：每张独占一行（落点前面有字先换行、后面有字在图后换行），一步撤销，插完光标在图后面；组字期间欠着，确认后插；
// - 粘贴 / 拖进：自家类型（存的形式）→ 令牌换成附件；图片文件 / 图片数据 → 后台存进目录（转码、写盘不在主线程）、
//   回主线程插——**按「是哪个编辑器、哪条便签」落**（等的这一下用户换了便签、关了便签就不插，文件变孤儿由清理收）；
// - 复制 / 剪切 / 拖出：自家的存的形式 + 纯文本（图片写「[图片]」）+ 选区正好一张图时再写那张图本身；
// - 右键「插入图片…」：不模态的选文件面板（本 App 不在前台时先激活，选完把前台还给原来的 App、键盘还给这条便签）。
// 三条红线照旧（mac-overlay-panel §3）：输入法组字期间不动属性、有没处理完的编辑时不在选区回调里动属性、
// 打进去的字永远是基础样式。插图和改宽度都走 shouldChangeText → 改 → didChangeText（一步撤销、照常重排和写出去）。

import AppKit
import ImageIO
import SwiftUI
import Synchronization
import UniformTypeIdentifiers

extension NoteTextView {
  // MARK: 命中

  /// 这一点（视图自己的坐标）上是哪张图：先按字形找到那个字，再看点在不在它那一块里
  /// （行尾、正文下面的空白不算）
  func imageChar(at point: NSPoint) -> Int? {
    guard let layoutManager, let textContainer, let storage = textStorage, storage.length > 0
    else { return nil }
    let origin = textContainerOrigin
    let local = NSPoint(x: point.x - origin.x, y: point.y - origin.y)
    guard local.x >= 0, local.y >= 0 else { return nil }
    let glyph = layoutManager.glyphIndex(for: local, in: textContainer)
    guard glyph < layoutManager.numberOfGlyphs else { return nil }
    let index = layoutManager.characterIndexForGlyph(at: glyph)
    guard index < storage.length,
      storage.attribute(.attachment, at: index, effectiveRange: nil) is NoteImageAttachment,
      let rect = imageRect(ofCharacterAt: index)
    else { return nil }
    return rect.insetBy(dx: -2, dy: -2).contains(point) ? index : nil
  }

  /// 第 index 个字（是图片附件）在视图里占的那一块。**按真排出来的那一块算**：布局代理把含附件的那个行片段的
  /// usedRect 收成了图那一块（NoteStyles.centerLine），`boundingRect(forGlyphRange:in:)` 给的正是它（实测和画出来的
  /// 图逐像素对得上）。不再自己调 attachmentBounds：附件的尺寸由 cell 的 cellFrame 按行片段宽报（F3），
  /// 描边、把手、命中都按这一块
  func imageRect(ofCharacterAt index: Int) -> NSRect? {
    guard let layoutManager, let textContainer, let storage = textStorage, index >= 0,
      index < storage.length,
      storage.attribute(.attachment, at: index, effectiveRange: nil) is NoteImageAttachment
    else { return nil }
    // 刚改过这一行（拖把手只改显示、重排过）：这一个字先排到，问出来的才是新的尺寸
    layoutManager.ensureLayout(forCharacterRange: NSRange(location: index, length: 1))
    let glyph = layoutManager.glyphIndexForCharacter(at: index)
    guard glyph < layoutManager.numberOfGlyphs else { return nil }
    let box = layoutManager.boundingRect(
      forGlyphRange: NSRange(location: glyph, length: 1), in: textContainer)
    guard box.width > 0.5, box.height > 0.5 else { return nil }
    let origin = textContainerOrigin
    return NSRect(
      x: box.minX + origin.x, y: box.minY + origin.y, width: box.width, height: box.height)
  }

  /// 第 index 张图右下角的拖动把手（12 pt 的方块，贴着图里侧 1 pt）
  func handleRect(ofImageAt index: Int) -> NSRect? {
    guard let rect = imageRect(ofCharacterAt: index) else { return nil }
    let side = NoteImageLayout.handle
    guard rect.width > side + 2, rect.height > side + 2 else { return nil }
    return NSRect(
      x: rect.maxX - side - 1, y: rect.maxY - side - 1, width: side, height: side)
  }

  /// 这一点（视图自己的坐标）是不是在某个把手上（把手只在悬停或选中时显示，鼠标在图上时本来就是悬停）：是就给那张图
  func imageHandle(at point: NSPoint) -> Int? {
    guard let index = imageChar(at: point), let handle = handleRect(ofImageAt: index),
      handle.contains(point)
    else { return nil }
    return index
  }

  /// 选区正好是一张图时那个字（选中整张：⌫ 删、复制时再写图片本身都按它）
  func selectedImageChar() -> Int? {
    let selection = selectedRange()
    guard selection.length == 1, let storage = textStorage, selection.location < storage.length,
      storage.attribute(.attachment, at: selection.location, effectiveRange: nil)
        is NoteImageAttachment
    else { return nil }
    return selection.location
  }

  /// 第 index 个字的附件 cell
  func imageCell(at index: Int) -> NoteImageAttachmentCell? {
    guard let storage = textStorage, index >= 0, index < storage.length,
      let attachment = storage.attribute(.attachment, at: index, effectiveRange: nil)
        as? NoteImageAttachment
    else { return nil }
    return attachment.attachmentCell as? NoteImageAttachmentCell
  }

  /// 第 index 个字是哪张图（令牌里记的编号、扩展名、宽度）
  func picture(at index: Int) -> NoteImages.Image? {
    guard let storage = textStorage, index >= 0, index < storage.length else { return nil }
    return (storage.attribute(.attachment, at: index, effectiveRange: nil) as? NoteImageAttachment)?
      .picture
  }

  // MARK: 画（选中描边、拖动把手）

  /// 鼠标停到哪张图上了：换了一张就把旧的那块和新那块标成要重画（把手在悬停时也显示）
  func updateHoveredImage(at point: NSPoint) {
    let found = imageChar(at: point)
    guard found != hoveredImage else { return }
    for index in [hoveredImage, found].compactMap({ $0 }) {
      if let rect = imageRect(ofCharacterAt: index) {
        setNeedsDisplay(rect.insetBy(dx: -3, dy: -3), avoidAdditionalLayout: true)
      }
    }
    hoveredImage = found
  }

  /// 选中 / 悬停的图片：选中时一圈强调色描边，选中或悬停时右下角一个把手（画在字和选区上面，super.draw 之后调）
  func drawImageChrome(in dirtyRect: NSRect) {
    let selected = selectedImageChar()
    var shown = [selected, hoveredImage].compactMap { $0 }
    shown = shown.reduce(into: []) { list, index in
      if !list.contains(index) { list.append(index) }
    }
    guard !shown.isEmpty else { return }
    for index in shown {
      guard let rect = imageRect(ofCharacterAt: index), rect.intersects(dirtyRect) else { continue }
      if index == selected {
        let path = NSBezierPath(
          roundedRect: rect.insetBy(dx: -1.5, dy: -1.5),
          xRadius: NoteImageLayout.corner + 1.5, yRadius: NoteImageLayout.corner + 1.5)
        path.lineWidth = 2
        NSColor(Style.brand).setStroke()
        path.stroke()
      }
      if let handle = handleRect(ofImageAt: index), handle.intersects(dirtyRect) {
        drawHandle(handle)
      }
    }
  }

  /// 把手：强调色的圆角方块 + 两条白色的斜线（右下角拉伸）
  private func drawHandle(_ rect: NSRect) {
    let path = NSBezierPath(roundedRect: rect, xRadius: 3, yRadius: 3)
    NSColor(Style.brand).setFill()
    path.fill()
    NSColor.white.setStroke()
    let lines = NSBezierPath()
    lines.lineWidth = 1.2
    lines.lineCapStyle = .round
    for offset in [CGFloat(3), 6] {
      lines.move(to: NSPoint(x: rect.minX + offset, y: rect.minY + 3))
      lines.line(to: NSPoint(x: rect.maxX - 3, y: rect.maxY - offset))
    }
    lines.stroke()
  }

  // MARK: 拖把手改宽度

  /// 拖了多少 → 新的宽度（纯函数）：夹在最小宽度和正文可用宽之间（锁比例由算尺寸那一步管）
  static func draggedWidth(from start: CGFloat, by delta: CGFloat, limit: CGFloat) -> CGFloat {
    let ceiling = max(limit, NoteImageLayout.minWidth)
    return min(max((start + delta).rounded(), NoteImageLayout.minWidth), ceiling)
  }

  /// 按在把手上：开始拖（不交给父类）。Esc 取消靠临时装一个按键监听
  func beginWidthDrag(at index: Int, event: NSEvent) {
    // 上一次拖动没收到松手（拖到一半弹了菜单、模态框）：先收掉，不然它的按键监听被下面覆盖、再也卸不掉，临时宽度也留在 cell 上
    cancelWidthDrag()
    guard let cell = imageCell(at: index), let rect = imageRect(ofCharacterAt: index) else {
      return
    }
    let point = convert(event.locationInWindow, from: nil)
    widthDrag = WidthDrag(
      index: index, cell: cell, startWidth: rect.width, startX: point.x, current: rect.width)
    isWidthDragCancelled = false
    setSelectedRange(NSRange(location: index, length: 1))
    widthMonitor = NSEvent.addLocalMonitorForEvents(matching: .keyDown) { [weak self] event in
      guard event.keyCode == 53, let self, self.widthDrag != nil else { return event }
      self.isWidthDragCancelled = true
      self.cancelWidthDrag()
      return nil
    }
  }

  /// 拖着：只改显示（cell 上临时的宽度 + 重排这一行），**不改字**。返回有没有在处理（false = 交给父类）
  func updateWidthDrag(with event: NSEvent) -> Bool {
    guard var drag = widthDrag else { return false }
    let point = convert(event.locationInWindow, from: nil)
    let width = Self.draggedWidth(
      from: drag.startWidth, by: point.x - drag.startX, limit: availableWidth)
    drag.current = width
    widthDrag = drag
    drag.cell.live.withLock { $0 = width }
    restyleImageLine(at: drag.index)
    return true
  }

  /// 松手：宽度变了才写进正文（一步撤销）。**先清 cell 上临时的宽度**：不清的话撤销换回来的是原来那个附件和
  /// cell（live 还挂着），存的宽度回去了、屏上还是拖出来的宽度；按住没拖就松手也一样——没记宽度的图会从此
  /// 钉在当时的宽度、不再跟着正文框变（F8）。宽度没变的也重排那一行，把临时宽度的影响收掉
  func commitWidthDrag() {
    guard let drag = widthDrag else { return }
    let width = Int(drag.current.rounded())
    finishWidthDrag()
    drag.cell.live.withLock { $0 = nil }
    if width != Int(drag.startWidth.rounded()) {
      replaceImageWidth(at: drag.index, width: width)
    } else {
      restyleImageLine(at: drag.index)
    }
  }

  /// Esc / 便签关了：回到原来的大小
  func cancelWidthDrag() {
    guard let drag = widthDrag else { return }
    finishWidthDrag()
    drag.cell.live.withLock { $0 = nil }
    restyleImageLine(at: drag.index)
  }

  /// 收尾：清状态、卸按键监听
  func finishWidthDrag() {
    widthDrag = nil
    isWidthDragCancelled = false
    if let widthMonitor {
      NSEvent.removeMonitor(widthMonitor)
      self.widthMonitor = nil
    }
  }

  private func restyleImageLine(at index: Int) {
    guard let storage = textStorage, index >= 0, index < storage.length else { return }
    restyle(storage.mutableString.lineRange(for: NSRange(location: index, length: 0)))
  }

  /// 把第 index 张图的宽度写进正文（换成一条记了新宽度的令牌；一步撤销）。
  /// 上限按存的字算（令牌长了几位）；宽度写坏（不在 40…4000）或 nil 时当没写宽度。可以直接调（单测用）
  @discardableResult
  func replaceImageWidth(at index: Int, width: Int?) -> Bool {
    guard var image = picture(at: index) else { return false }
    image.width = NoteImages.width(width)
    return replaceImage(at: index, with: image)
  }

  /// 第 index 个字（图片附件）换成另一张（新令牌；一步撤销，换完选中它）。同一张就不动。
  /// 上限按存的字算（令牌长了几位）
  @discardableResult
  func replaceImage(at index: Int, with image: NoteImages.Image) -> Bool {
    guard isEditable, let storage = textStorage, index >= 0, index < storage.length,
      let attachment = storage.attribute(.attachment, at: index, effectiveRange: nil)
        as? NoteImageAttachment
    else { return false }
    guard image != attachment.picture else { return true }
    if let maxBytes {
      let before = NoteImages.token(attachment.picture).utf8.count
      let after = NoteImages.token(image).utf8.count
      if after > before, reportedBytes - before + after > maxBytes {
        overflowed()
        return false
      }
    }
    let replacement = makeAttachment(for: image)
    let range = NSRange(location: index, length: 1)
    breakUndoCoalescing()
    guard shouldChangeText(in: range, replacementString: "\u{FFFC}") else { return false }
    storage.replaceCharacters(in: range, with: NSAttributedString(attachment: replacement))
    didChangeText()
    setSelectedRange(range)
    return true
  }

  // MARK: 右键图片的小菜单（宽度档位、拷贝；便签未来计划 D3 / D4）

  /// 右键菜单「宽度」那一节的名字
  static var imageWidthTitle: String { String(localized: "宽度") }

  /// 选区里的每张图（字的位置，从前到后）
  func selectedImageChars() -> [Int] {
    guard let storage = textStorage else { return [] }
    var found: [Int] = []
    for value in selectedRanges {
      let range = clamped(value.rangeValue, in: storage)
      guard range.length > 0 else { continue }
      storage.enumerateAttribute(.attachment, in: range) { value, run, _ in
        guard value is NoteImageAttachment else { return }
        found.append(contentsOf: run.location..<NSMaxRange(run))
      }
    }
    return found
  }

  /// 右键点在第 index 张图上：它在选区里就作用于选区里的每一张（几张一起改），不在就把选区换成它
  /// （菜单作用在哪张看得见：选中的描边）。菜单是「宽度」一节五档（现在是哪档打勾；几张不是同一档时都不勾）+ 拷贝
  func imageMenu(clicked index: Int?) -> NSMenu {
    if let index, !selectedRanges.contains(where: { NSLocationInRange(index, $0.rangeValue) }) {
      setSelectedRange(NSRange(location: index, length: 1))
    }
    let widths = Set(selectedImageChars().map { picture(at: $0)?.width })
    let current = widths.count == 1 ? NoteImages.WidthPreset(width: widths.first ?? nil) : nil
    let menu = NSMenu(title: Self.imageWidthTitle)
    menu.addItem(.sectionHeader(title: Self.imageWidthTitle))
    for (offset, preset) in NoteImages.WidthPreset.allCases.enumerated() {
      let item = NSMenuItem(
        title: preset.title, action: #selector(setImageWidthFromMenu(_:)), keyEquivalent: "")
      item.target = self
      item.tag = offset
      item.state = preset == current ? .on : .off
      menu.addItem(item)
    }
    menu.addItem(.separator())
    let crop = NSMenuItem(
      title: Self.cropTitle, action: #selector(cropImageFromMenu(_:)), keyEquivalent: "")
    crop.target = self
    menu.addItem(crop)
    let copy = NSMenuItem(
      title: String(localized: "拷贝"), action: #selector(copy(_:)), keyEquivalent: "")
    copy.target = self
    menu.addItem(copy)
    return menu
  }

  @objc func setImageWidthFromMenu(_ sender: NSMenuItem) {
    let presets = NoteImages.WidthPreset.allCases
    guard presets.indices.contains(sender.tag) else { return }
    setImageWidth(presets[sender.tag].width, at: selectedImageChars())
  }

  /// 这几张图都换成同一个宽度（nil = 原始大小）：一步撤销，选区不变（换的是一个字换一个字，位置不挪）
  @discardableResult
  func setImageWidth(_ width: Int?, at indexes: [Int]) -> Bool {
    let changing = indexes.filter {
      picture(at: $0).map { $0.width != NoteImages.width(width) } ?? false
    }
    guard isEditable, !changing.isEmpty else { return false }
    let selection = selectedRanges
    let manager = undoManager
    manager?.beginUndoGrouping()
    var changed = false
    for index in changing where replaceImageWidth(at: index, width: width) { changed = true }
    manager?.endUndoGrouping()
    selectedRanges = selection
    return changed
  }

  // MARK: 裁切（便签未来计划 D1 / D2；裁切层在 NoteImageCrop.swift）

  /// 右键图片小菜单里那一项
  static var cropTitle: String { String(localized: "裁切…") }

  /// 「裁切…」可不可用：选区正好一张图、文件在、没在组字、没在裁（上一次还在后台裁、还欠着没换进来也不行：
  /// 那一张换掉之后这一次就对不上了）
  var canCropSelectedImage: Bool {
    let chars = selectedImageChars()
    guard chars.count == 1, let picture = picture(at: chars[0]) else { return false }
    return canCrop(picture)
  }

  private func canCrop(_ picture: NoteImages.Image) -> Bool {
    isEditable && imageCrop == nil && imageCropTask == nil && pendingCrop == nil
      && !hasMarkedText() && enclosingScrollView != nil
      && imageStore?.size(of: picture.id, ext: picture.ext) != nil
  }

  @objc func cropImageFromMenu(_ sender: Any?) {
    let chars = selectedImageChars()
    if chars.count == 1 { beginImageCrop(at: chars[0]) }
  }

  /// 在正文的滚动区上盖裁切层（同一扇窗口，不另开、不碰激活），它当第一响应者（↩ / Esc 归它）
  @discardableResult
  func beginImageCrop(at index: Int) -> Bool {
    guard let picture = picture(at: index), canCrop(picture), let scroll = enclosingScrollView,
      let store = imageStore, let size = store.size(of: picture.id, ext: picture.ext)
    else { return false }
    let rotated = (5...8).contains(size.orientation)
    let pixels = CGSize(
      width: rotated ? size.pixelHeight : size.pixelWidth,
      height: rotated ? size.pixelWidth : size.pixelHeight)
    let view = NoteImageCropView(
      picture: picture, index: index, pixelSize: pixels,
      url: store.url(for: picture.id, ext: picture.ext))
    view.reportedAtStart = reported
    // 只收这一层自己的结果（收起之后晚到的、换了一层之后旧的那层的都不算）
    view.onDone = { [weak self, weak view] rect in
      if let self, imageCrop === view { endImageCrop(rect) }
    }
    view.onCancel = { [weak self, weak view] in
      if let self, imageCrop === view { endImageCrop(nil) }
    }
    scroll.addSubview(view, positioned: .above, relativeTo: nil)
    imageCrop = view
    // **先 makeKey 再 makeFirstResponder**（同「插入图片…」F6）：那叠里悬停打开的便签不是 key，只 makeFirstResponder
    // 的话 ↩ / Esc 落到前台的 App 里
    window?.makeKey()
    window?.makeFirstResponder(view)
    // 正文框藏起来：它自己的追踪区还会收鼠标移动、把光标设回箭头 / I 形，盖掉裁切层的缩放箭头和手（藏起来的视图
    // 不收追踪区的事件、没有光标矩形）；悬停的把手也一起清掉
    clearHoveredImage()
    isHidden = true
    return true
  }

  /// 收起裁切层，键盘还给正文；rect（左上角原点的像素框）不是 nil 就去裁
  func endImageCrop(_ rect: CGRect?) {
    guard let view = imageCrop else { return }
    imageCrop = nil
    let hadFocus = window?.firstResponder === view
    view.removeFromSuperview()
    isHidden = false
    if hadFocus { window?.makeFirstResponder(self) }
    guard let rect else { return }
    cropImage(
      view.picture, at: view.index, to: rect, fullWidth: Int(view.pixelSize.width),
      captured: view.reportedAtStart)
  }

  /// 在主线程外裁好、另存一张新图（NoteImageStore.crop），回来换进正文：令牌换成新编号，记了宽度的按比例换算
  /// （NoteImages.croppedWidth），一步撤销，选区照原样（一个字换一个字，位置不挪；开始裁的时候选中的就是这张图，
  /// 没动过就还是它）。**回来时认目标**：还是这条便签、这个正文框还在窗口里、那张图还在（cropTarget，captured 是
  /// 开始裁时的正文）才换；不然新文件变孤儿、由 30 天的清理收。回来时正在组字：欠着（pendingCrop），组字确认后
  /// 下一轮换。存不成：提示音 + 刘海岛说为什么
  func cropImage(
    _ picture: NoteImages.Image, at index: Int, to rect: CGRect, fullWidth: Int, captured: String
  ) {
    guard let store = imageStore else { return rejectImage(.unreadable) }
    let url = store.url(for: picture.id, ext: picture.ext)
    let directory = store.directory
    let noteID = identifier?.rawValue
    // 弱持有：裁的那一下正文框没了（便签收起、换了一条）就不换，新文件由 30 天的清理收；欠着的那一下（pendingCrop）
    // 存在自己身上，也只弱持有
    imageCropTask = Task { @MainActor [weak self] in
      let result = await NoteImageStore.crop(fileAt: url, to: rect, in: directory)
      guard let self else { return }
      defer { imageCropTask = nil }
      switch result {
      case .success(var stored):
        store.remember(stored)
        stored.image.width = NoteImages.croppedWidth(
          picture.width, from: fullWidth, to: Int(rect.width))
        let image = stored.image
        let replace = { [weak self] in
          guard let self, isEditable, window != nil, identifier?.rawValue == noteID,
            let target = cropTarget(picture, at: index, captured: captured)
          else { return }
          // 等存图回来才做的：落在自动的「一个事件一组」之外，自己开一组
          let selection = selectedRanges
          let manager = undoManager
          manager?.beginUndoGrouping()
          replaceImage(at: target, with: image)
          manager?.endUndoGrouping()
          selectedRanges = selection
        }
        if hasMarkedText() { pendingCrop = replace } else { replace() }
      case .failure(let reason):
        rejectImage(reason)
      }
    }
  }

  /// 组字确认之后补上欠着的裁切换图（settle 排到下一轮的）
  @objc func replacePendingCrop() {
    guard !hasMarkedText(), let replace = pendingCrop else { return }
    pendingCrop = nil
    replace()
  }

  /// 裁完回来换哪个字：正文没变就是原来那个；变了，同一张图（编号、宽度都一样）在正文里只剩一处就换它，
  /// 几处（分不清是哪个）、没了都不换
  func cropTarget(_ picture: NoteImages.Image, at index: Int, captured: String) -> Int? {
    if reported == captured { return self.picture(at: index) == picture ? index : nil }
    guard let storage = textStorage else { return nil }
    var found: [Int] = []
    storage.enumerateAttribute(.attachment, in: NSRange(location: 0, length: storage.length)) {
      value, range, _ in
      if (value as? NoteImageAttachment)?.picture == picture { found.append(range.location) }
    }
    return found.count == 1 ? found[0] : nil
  }

  // MARK: 插图

  /// 往正文里插几张图（每张独占一行、一步撤销、插完光标落到图下面那一行的行首）。
  /// range = nil 时插在当前选区；给了区间就换掉那一段（异步存完图回来时用的是**发起那一刻的选区**，F23）。
  /// **正在组字时欠着**（动字会打断组字）：记下来、**追加**（连着欠两批不许把前一批顶掉），组字确认之后由 settle 补
  func insert(images: [NoteImages.Image], at range: NSRange? = nil) {
    guard !images.isEmpty, isEditable else { return }
    guard !hasMarkedText() else {
      pendingImages.append(contentsOf: images)
      if pendingImagesAt == nil { pendingImagesAt = range }
      return
    }
    insertNow(images, at: range)
  }

  /// 组字确认之后补上欠着的插图
  func insertPendingImages() {
    guard !pendingImages.isEmpty else { return }
    let images = pendingImages
    let at = pendingImagesAt
    pendingImages = []
    pendingImagesAt = nil
    insertNow(images, at: at)
  }

  private func insertNow(_ images: [NoteImages.Image], at range: NSRange?) {
    guard let storage = textStorage, !images.isEmpty else { return }
    let range = range.map { clamped($0, in: storage) } ?? selectedRange()
    let plan = NoteImages.insertion(
      in: storage.mutableString, replacing: range, count: images.count)
    let replacement = NSMutableAttributedString()
    if plan.lead { replacement.append(NSAttributedString(string: "\n")) }
    for (offset, image) in images.enumerated() {
      if offset > 0 { replacement.append(NSAttributedString(string: "\n")) }
      replacement.append(NSAttributedString(attachment: makeAttachment(for: image)))
    }
    if plan.trail { replacement.append(NSAttributedString(string: "\n")) }
    guard canFit(replacing: range, with: replacement) else { return }
    breakUndoCoalescing()
    guard shouldChangeText(in: range, replacementString: replacement.string) else { return }
    storage.replaceCharacters(in: range, with: replacement)
    didChangeText()
    let caret = min(range.location + plan.caret, storage.length)
    setSelectedRange(NSRange(location: caret, length: 0))
    scrollRangeToVisible(selectedRange())
  }

  /// 用一段富文本换掉 range（粘贴自家类型、去掉占位字符的纯文本走这里）：一步撤销，光标放到换完的后面
  @discardableResult
  func replaceSelection(with replacement: NSAttributedString, at range: NSRange) -> Bool {
    guard isEditable, let storage = textStorage else { return false }
    let range = clamped(range, in: storage)
    guard canFit(replacing: range, with: replacement) else { return false }
    breakUndoCoalescing()
    guard shouldChangeText(in: range, replacementString: replacement.string) else { return false }
    storage.replaceCharacters(in: range, with: replacement)
    didChangeText()
    let caret = min(range.location + replacement.length, storage.length)
    setSelectedRange(NSRange(location: caret, length: 0))
    scrollRangeToVisible(selectedRange())
    return true
  }

  /// range 夹进正文的长度里。**不能直接用 NSIntersectionRange**：零长度的区间（光标、行尾）和别的区间算交集会塌成 {0,0}，
  /// 光标在正文末尾时粘进来的东西会跑到开头。两头再挪到**整字的边上**：不把一个表情（代理对）拆成两半——落单的
  /// 代理项后面要是接着一张折到下一行的图，TextKit 1 排版死循环（复查时随机编辑测试找到的，独立小程序复现在
  /// macos/build/research/notes-images-proto/lone-surrogate-loop.swift；界面上的选区本来就不会停在半个字上，这里兜底）
  func clamped(_ range: NSRange, in storage: NSTextStorage) -> NSRange {
    let text = storage.mutableString
    var location = min(max(range.location, 0), storage.length)
    var end = min(max(NSMaxRange(range), location), storage.length)
    let isCaret = end == location
    if location < text.length {
      location = text.rangeOfComposedCharacterSequence(at: location).location
    }
    if isCaret { return NSRange(location: location, length: 0) }
    if end < text.length {
      let around = text.rangeOfComposedCharacterSequence(at: end)
      if around.location < end { end = NSMaxRange(around) }
    }
    end = max(end, location)
    return NSRange(location: location, length: end - location)
  }

  /// 这一段富文本按存的字算多少字节（附件按它的令牌那么长）
  func storedByteCount(of attributed: NSAttributedString) -> Int {
    guard attributed.length > 0 else { return 0 }
    let text = attributed.string as NSString
    var total = 0
    attributed.enumerateAttribute(
      .attachment, in: NSRange(location: 0, length: attributed.length)
    ) { value, range, _ in
      if let attachment = value as? NoteImageAttachment {
        total += NoteImages.token(attachment.picture).utf8.count * range.length
      } else {
        total += text.substring(with: range).utf8.count
      }
    }
    return total
  }

  /// 换完会不会超过正文上限（按存的形式算：一张图不会因为附件字符短就放过）。超了就提示音 + 报告
  func canFit(replacing range: NSRange, with replacement: NSAttributedString) -> Bool {
    guard let maxBytes else { return true }
    let removed = storedByteCount(of: range)
    let added = storedByteCount(of: replacement)
    guard added > removed, reportedBytes - removed + added > maxBytes else { return true }
    overflowed()
    return false
  }

  // MARK: 粘贴 / 拖进

  /// 剪贴板里有没有我们处理得了的图片（右键菜单 / 主菜单「粘贴」的可用状态：只有图时也要能点）
  func canPasteImages(from pasteboard: NSPasteboard) -> Bool {
    if pasteboard.string(forType: Self.noteTextType) != nil { return true }
    if !Self.imageFileURLs(in: pasteboard).isEmpty { return true }
    // 有非空的纯文字：照现在的路走（父类那边本来就可用）
    if Self.hasText(in: pasteboard) { return false }
    return Self.firstImageData(in: pasteboard) != nil
  }

  /// 剪贴板里有没有要当字粘的纯文字（「拷贝图像」顺带的那个网址不算）
  static func hasText(in pasteboard: NSPasteboard) -> Bool {
    !(pasteboard.string(forType: .string) ?? "").isEmpty && !Paster.isImageWithAddress(pasteboard)
  }

  /// 粘贴 / 拖进：读剪贴板的顺序见 paste(_:)。处理了返回 true
  @discardableResult
  func pasteImages(from pasteboard: NSPasteboard) -> Bool {
    guard isEditable, textStorage != nil else { return false }
    // ① 自家类型（便签正文，存的形式）：按令牌换成附件插进来，引用同一个文件、不复制文件
    if let stored = pasteboard.string(forType: Self.noteTextType) {
      pasteStored(stored)
      return true
    }
    // ② 图片文件：每张存进目录、各插一张
    let urls = Self.imageFileURLs(in: pasteboard)
    if !urls.isEmpty {
      storeAndInsert(files: urls, at: selectedRange())
      return true
    }
    // ③ 有非空的纯文字：照现在走（粘成链接 / 照常粘贴纯文本）
    if Self.hasText(in: pasteboard) { return false }
    // ④ 只有图片数据（截图、浏览器里「拷贝图像」）
    if let data = Self.firstImageData(in: pasteboard) {
      storeAndInsert(data: data, at: selectedRange())
      return true
    }
    return false
  }

  /// 贴一段「存的形式」的正文（自家类型）：令牌换成附件、引用同一个文件；文件不在的照样插，画占位框
  func pasteStored(_ stored: String) {
    guard isEditable, textStorage != nil else { return }
    let replacement = NoteImageAttachment.editorString(
      from: stored, base: baseAttributes
    ) { makeAttachment(for: $0) }
    replaceSelection(with: replacement, at: selectedRange())
  }

  /// 拖进来（落点由系统先设成选区）：自家的类型、**图片文件**、图片数据；别的交给父类。
  /// 判的顺序和粘贴同一条（F5）：有非空的纯文字、又没有图片文件时交给父类按字读——表格、文稿里拖一段带
  /// 「渲染图」的字进来，用户要的是字
  func readImageSelection(from pboard: NSPasteboard, type: NSPasteboard.PasteboardType) -> Bool {
    guard isEditable else { return false }
    if type == Self.noteTextType {
      guard let stored = pboard.string(forType: type) else { return false }
      pasteStored(stored)
      return true
    }
    let urls = Self.imageFileURLs(in: pboard)
    if !urls.isEmpty {
      storeAndInsert(files: urls, at: selectedRange())
      return true
    }
    if Self.hasText(in: pboard) { return false }
    if type == .fileURL { return false }
    guard UTType(type.rawValue)?.conforms(to: .image) == true,
      let data = pboard.data(forType: type), !data.isEmpty
    else { return false }
    storeAndInsert(data: data, at: selectedRange())
    return true
  }

  /// 剪贴板里是图片的文件（UTType 属于 .image 的）
  /// 剪贴板里的图片文件（快速记一条贴图也用，X5）
  static func imageFileURLs(in pasteboard: NSPasteboard) -> [URL] {
    let options: [NSPasteboard.ReadingOptionKey: Any] = [
      .urlReadingFileURLsOnly: true,
      .urlReadingContentsConformToTypes: [UTType.image.identifier],
    ]
    return (pasteboard.readObjects(forClasses: [NSURL.self], options: options) as? [URL]) ?? []
  }

  /// 剪贴板里的第一份图片数据。**先取 PNG / JPEG / HEIC / GIF**（多半就是原图、体积小），没有再取 TIFF 等：
  /// 预览、浏览器「拷贝图像」常常先给未压缩的 TIFF，一张 1200 万像素的照片约 48 MB，直接取它会说「太大了」（F14）
  static func firstImageData(in pasteboard: NSPasteboard) -> Data? {
    let types = pasteboard.types ?? []
    let preferred = [
      "public.png", "public.jpeg", "public.heic", "public.heif", "com.compuserve.gif",
    ]
    for id in preferred {
      let type = NSPasteboard.PasteboardType(id)
      if types.contains(type), let data = pasteboard.data(forType: type), !data.isEmpty {
        return data
      }
    }
    for type in types where UTType(type.rawValue)?.conforms(to: .image) == true {
      if let data = pasteboard.data(forType: type), !data.isEmpty { return data }
    }
    return nil
  }

  /// 图片文件 / 图片数据：**在主线程外**转码写盘，回主线程再插。插的时候按「是哪个编辑器、哪条便签」落：
  /// 等的这一下用户换了便签、关了便签就不插（文件变孤儿，由 30 天的清理收）。插的位置用发起时的选区；
  /// 这期间正文变了就插在当前光标处
  func storeAndInsert(files: [URL], at range: NSRange) {
    guard let store = imageStore else {
      return rejectImage(.unreadable)
    }
    let directory = store.directory
    let noteID = identifier?.rawValue
    let captured = reported
    Task { @MainActor in
      var images: [NoteImages.Image] = []
      var rejection: NoteImageStore.Rejection?
      for url in files {
        switch await NoteImageStore.store(fileAt: url, in: directory) {
        case .success(let stored):
          store.remember(stored)
          images.append(stored.image)
        case .failure(let reason):
          rejection = rejection ?? reason
        }
      }
      if let rejection { rejectImage(rejection) }
      insertStored(images, at: range, noteID: noteID, captured: captured)
    }
  }

  /// 同上，剪贴板里的图片数据
  func storeAndInsert(data: Data, at range: NSRange) {
    guard let store = imageStore else {
      return rejectImage(.unreadable)
    }
    let directory = store.directory
    let noteID = identifier?.rawValue
    let captured = reported
    Task { @MainActor in
      switch await NoteImageStore.store(data: data, in: directory) {
      case .success(let stored):
        store.remember(stored)
        insertStored([stored.image], at: range, noteID: noteID, captured: captured)
      case .failure(let reason):
        rejectImage(reason)
      }
    }
  }

  private func insertStored(
    _ images: [NoteImages.Image], at range: NSRange, noteID: String?, captured: String
  ) {
    guard !images.isEmpty, isEditable, window != nil, identifier?.rawValue == noteID else {
      return
    }
    // 正文没变就换掉发起时的**那一段选区**（不只是 location：选中的字要被换掉）；变了就插在当前光标处
    let at = reported == captured ? range : selectedRange()
    // 这一步是等存图的那一下回来之后才做的：可能落在自动的「一个事件一组」之外（单测里干脆关掉了自动分组），
    // 自己开一组，插图始终是一步撤销
    let manager = undoManager
    manager?.beginUndoGrouping()
    insert(images: images, at: at)
    manager?.endUndoGrouping()
  }

  /// 拒收 / 存不成：提示音 + 说一句为什么（刘海岛的标题 + 说明分开传）
  private func rejectImage(_ rejection: NoteImageStore.Rejection) {
    NSSound.beep()
    onImageProblem(rejection.noticeTitle, rejection.noticeDetail)
  }

  // MARK: 复制 / 剪切 / 拖出

  /// 写剪贴板：自家的存的形式（带令牌，贴回便签图一起过去）+ 给别的 App 的——
  /// - **选区正好是一张图**：只写那张图本身（原字节原类型，不是 PNG 的再加一份 PNG），**不写纯文本**：同时有字和图时
  ///   大多数 App 先拿字，贴出来就是「[图片]」两个字（2026-10-18 用户真机报）；
  /// - 字里夹着图：纯文本（图片写「[图片]」，给只认字的地方）+ 一份 RTFD（字 + 真的图片附件，给备忘录、邮件、文稿、
  ///   聊天工具这类认富文本的 App）；
  /// - 只有字：纯文本。
  /// 没有选区（或者选的是空）给 nil，交给父类
  func writeNoteSelection(to pboard: NSPasteboard) -> Bool? {
    guard let storage = textStorage else { return nil }
    var stored: [String] = []
    var plain: [String] = []
    for value in selectedRanges {
      let range = clamped(value.rangeValue, in: storage)
      guard range.length > 0 else { continue }
      let slice = NoteImageAttachment.stored(
        from: storage.attributedSubstring(from: range))
      stored.append(slice)
      // 纯文本去掉颜色的标记（只去颜色的；** 这些照旧原样——那是用户自己打的）；自家类型照存的形式
      plain.append(NoteMarkdown.strippingColors(from: NoteImages.display(slice)))
    }
    guard !stored.isEmpty else { return nil }
    let image = selectedImageChar().flatMap { imageWrite(forCharacterAt: $0) }
    let rich = image == nil ? richText(from: stored) : nil
    var types: [NSPasteboard.PasteboardType] = [Self.noteTextType]
    if let image {
      types.append(image.type)
      if image.png != nil, image.type != .png { types.append(.png) }
    } else {
      if rich != nil { types.append(.rtfd) }
      types.append(.string)
    }
    pboard.declareTypes(types, owner: nil)
    pboard.setString(stored.joined(separator: "\n"), forType: Self.noteTextType)
    if let image {
      pboard.setData(image.data, forType: image.type)
      if let png = image.png, image.type != .png { pboard.setData(png, forType: .png) }
    } else {
      if let rich { pboard.setData(rich, forType: .rtfd) }
      pboard.setString(plain.joined(separator: "\n"), forType: .string)
    }
    return true
  }

  /// 字里夹着图的选区给认富文本的 App 的那一份（RTFD）：字同纯文本那份（颜色的标记去掉，别的 Markdown 标记照原样），
  /// 图换成真的图片附件（原文件的字节）；文件不在的图写「[图片]」。没有图给 nil（只写纯文本就够了）。
  /// 只带字体、不带颜色：便签的墨是跟着外观变的动态色，写进去会按当时的外观定死（深色外观下复制出来是浅色的字）
  /// ponytail: 图在 RTFD 里是原图大小，不带便签里拖过的显示宽度；要的话给附件设 bounds（各 App 认不认不一定）
  private func richText(from stored: [String]) -> Data? {
    guard stored.contains(where: NoteImages.containsToken) else { return nil }
    let font = baseAttributes[.font] as? NSFont ?? .systemFont(ofSize: NSFont.systemFontSize)
    let attributes: [NSAttributedString.Key: Any] = [.font: font]
    let result = NSMutableAttributedString()
    func appendText(_ text: String) {
      guard !text.isEmpty else { return }
      result.append(
        NSAttributedString(string: NoteMarkdown.strippingColors(from: text), attributes: attributes)
      )
    }
    for (offset, piece) in stored.enumerated() {
      if offset > 0 { appendText("\n") }
      let text = piece as NSString
      var last = 0
      for match in NoteImages.matches(in: text) {
        appendText(
          text.substring(with: NSRange(location: last, length: match.range.location - last)))
        last = NSMaxRange(match.range)
        guard let url = imageStore?.url(for: match.image.id, ext: match.image.ext),
          let data = try? Data(contentsOf: url)
        else {
          appendText(NoteImages.placeholder)
          continue
        }
        let wrapper = FileWrapper(regularFileWithContents: data)
        wrapper.preferredFilename = "\(match.image.id.uuidString).\(match.image.ext)"
        result.append(NSAttributedString(attachment: NSTextAttachment(fileWrapper: wrapper)))
      }
      appendText(text.substring(from: last))
    }
    return result.rtfd(from: NSRange(location: 0, length: result.length), documentAttributes: [:])
  }

  /// 选区正好是一张图时要写的图片本身：原文件的字节和类型；不是 PNG 的再加一份 PNG。
  /// ponytail: 转 PNG 在主线程上做（用户主动复制一张图，几 MB 是几十毫秒）；大图卡了再挪后台、异步写
  private func imageWrite(forCharacterAt index: Int)
    -> (data: Data, type: NSPasteboard.PasteboardType, png: Data?)?
  {
    guard let storage = textStorage,
      let attachment = storage.attribute(.attachment, at: index, effectiveRange: nil)
        as? NoteImageAttachment, let data = try? Data(contentsOf: attachment.url)
    else { return nil }
    let type =
      UTType(filenameExtension: attachment.picture.ext).map {
        NSPasteboard.PasteboardType($0.identifier)
      } ?? .tiff
    guard attachment.picture.ext != "png" else { return (data, type, nil) }
    return (data, type, Self.pngData(from: data))
  }

  /// 转一份 PNG（ImageIO；转不出来给 nil）
  static func pngData(from data: Data) -> Data? {
    guard let source = CGImageSourceCreateWithData(data as CFData, nil),
      let image = CGImageSourceCreateImageAtIndex(source, 0, nil)
    else { return nil }
    let output = NSMutableData()
    guard
      let destination = CGImageDestinationCreateWithData(
        output, UTType.png.identifier as CFString, 1, nil)
    else { return nil }
    CGImageDestinationAddImage(destination, image, nil)
    guard CGImageDestinationFinalize(destination) else { return nil }
    return output as Data
  }

  // MARK: 缩略图解好了

  /// 缩略图在后台解好了：只失效那张图所在的字（不重排、不动属性、不改行高——尺寸缓存是载入时就有的）
  func imageThumbnailArrived(image id: UUID?) {
    guard let id, let storage = textStorage else { return }
    storage.enumerateAttribute(.attachment, in: NSRange(location: 0, length: storage.length)) {
      value, range, _ in
      guard let attachment = value as? NoteImageAttachment, attachment.picture.id == id else {
        return
      }
      layoutManager?.invalidateDisplay(forCharacterRange: range)
    }
  }

  // MARK: 插入图片…（选文件面板）

  /// 右键菜单的「插入图片…」：不模态的选文件面板（只能选图片、可多选）。本 App 不在前台时激活、面板提到最前
  /// （FilePanel），选完把前台还给原来的 App、键盘还给这条便签的正文
  @objc func insertImageFromPanel(_ sender: Any? = nil) {
    guard isEditable, imageStore != nil else { return NSSound.beep() }
    let panel = NSOpenPanel()
    panel.allowsMultipleSelection = true
    panel.canChooseDirectories = false
    panel.canChooseFiles = true
    panel.allowedContentTypes = [.image]
    panel.prompt = String(localized: "插入")
    panel.message = String(localized: "选要插进便签的图片")
    let range = selectedRange()
    // 激活、提到最前（不然开在前台 App 后面，看着像没反应）、关掉后还回去都在 FilePanel 里
    FilePanel.begin(panel) { [weak self] response in
      guard let self else { return }
      // 键盘还给这条便签的正文：**先 makeKey 再 makeFirstResponder**（那叠和浮动便签是不激活本 App 的面板，
      // 只 makeFirstResponder 的话前台还在原来的 App，选完直接打字会落到那边，F6）
      self.window?.makeKey()
      self.window?.makeFirstResponder(self)
      guard response == .OK, !panel.urls.isEmpty else { return }
      self.storeAndInsert(files: panel.urls, at: range)
    }
  }
}
