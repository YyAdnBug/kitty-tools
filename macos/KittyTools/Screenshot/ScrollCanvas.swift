// 长图标注窗口里的画布（标注第 2 批）：下面是长图本身，上面是标注层，鼠标和键盘的标注交互都在这里。
// 手感和截图框选里的标注一条条对齐（拍板 B2）：十种工具（数字键 1–0，再按一次收起）、画完自动选中、拖手柄改大小
// （⇧ 约束）、拖本体移动（⇧ 锁轴）、⌥ 拖复制、⌘D 复制、方向键微调（⇧ 10 点）、双击文字重新编辑、双击弯曲手柄拉直、
// ⌫ 删除、⌘Z / ⇧⌘Z 撤销重做；长图这边多两条：空格 + 拖动平移画布，画到窗口边自动滚（B3）。
// 画面只画看得见的那一段（长图上限 30000 像素高，整张贴给图层会撞 GPU 纹理上限，第 1 批的注释）；
// 标注层是和遮罩共用的 AnnotationCanvas（只重画变了的那块，选中框和手柄也画在它里面）。
// 坐标系同截图标注：点、原点左下，所以 Annotation 的画法、命中、手柄、导出一字不改地用。
// 裁剪（第四轮体检 X17，键 X / 工具栏的裁剪钮）：框外压暗、八个手柄，拖手柄改大小、拖框里挪、框外拖一个新的；↩ / 再按 X 收下，
// Esc 退回进来之前的样子。出图按框裁（croppedOutput：原图、标注都跟着平移，历史里接着改的是裁好的这一张）。

import AppKit
import Carbon.HIToolbox

final class ScrollCanvas: NSView, NSTextViewDelegate {
  let image: CGImage
  /// 像素 / 点
  let scale: CGFloat

  // 标注（同遮罩里的那套；单测直接设它们摆状态）
  var annotations: [Annotation] = [] { didSet { syncAnnotations() } }
  var tool: Annotation.Tool? {
    didSet {
      refreshCursor()
      onState()
    }
  }
  var selectedAnnotation: UUID? {
    didSet {
      updateChrome()
      onState()
    }
  }
  /// 新标注用的颜色和粗细
  var style = Annotation.Style()
  var styleDefaults = UserDefaults.standard
  /// 画布缩放：选中框和手柄的线宽按它补偿
  var zoom: CGFloat = 1 {
    didSet {
      updateChrome()
      cropLayer.zoom = zoom
    }
  }
  /// 工具、选中、撤销栈、样式变了：窗口更新工具栏和样式托盘
  var onState: () -> Void = {}

  /// 样式托盘显示的样式：输入中的文字 > 选中的标注 > 新标注用的
  var shownStyle: Annotation.Style { editor?.style ?? selected?.style ?? style }
  /// 样式托盘跟着谁：同上的优先级（都没有就不出托盘）
  var styleOwner: Annotation.Tool? { editor != nil ? .text : selected?.tool ?? tool }
  /// 选中的序号的编号（托盘出「编号 − n +」）；选中的不是序号、正在输入文字时 nil
  var selectedCounterNumber: Int? {
    guard editor == nil, case .counter(let number, _)? = selected?.shape else { return nil }
    return number
  }
  var canUndo: Bool { !undoStack.isEmpty }
  var canRedo: Bool { !redoStack.isEmpty }
  var hasAnnotations: Bool { !annotations.isEmpty || editor != nil }
  /// 正在输入文字（还没收下）
  var isTyping: Bool { editor != nil }

  private let overlay: AnnotationCanvas
  /// 裁剪框那一层（框外压暗、边框和手柄），盖在标注层上面，不接鼠标
  private let cropLayer = CropLayerView()
  /// 裁剪框（图的点坐标）：nil = 不裁
  private(set) var crop: CGRect? { didSet { syncCrop() } }
  /// 正在调裁剪框（框外压暗 + 手柄；鼠标拖的是框）
  private(set) var isCropping = false {
    didSet {
      syncCrop()
      refreshCursor()
      onState()
    }
  }
  /// 进裁剪之前的框（Esc 退回它）
  private var cropBefore: CGRect?
  /// 框外按下拖新框之前的那个框（拖出来太小 = 单击了一下，退回它）
  private var cropAtPress: CGRect?
  private var draft: Annotation? { didSet { syncAnnotations() } }
  /// 「更多样式」的滑杆拖起来之前的标注（松手时按它记一步撤销）
  private var styleBefore: [Annotation]?
  /// 荧光笔这一笔落在哪行字上（TextRow；没贴上是 nil）
  private var textRow: TextRow?
  private var undoStack: [[Annotation]] = []
  private var redoStack: [[Annotation]] = []
  private var editor: Editor?
  private var drag: Drag?
  private var modifiers: NSEvent.ModifierFlags = []
  private var dragPoint: CGPoint?
  /// 鼠标位置（光标按它重设）
  private var mouse: CGPoint?
  /// 按下鼠标前就按着的空格不算平移（同框选）
  private var isSpaceDown = false
  /// 按下时压在弯曲手柄上的那条：双击拉直要两下都按在它上面
  private var bendPressed: UUID?
  /// 连击的第二下按着：松手时没拖开才做（拉直、改字）
  private var doubleClick: (start: CGPoint, action: () -> Void)?

  private struct Editor {
    let field: EditorField
    /// 每个输入框自己的撤销记录（共用窗口的会串到已经收掉的输入框上）
    let undo = UndoManager()
    let id: UUID?
    let origin: CGPoint
    var style: Annotation.Style
  }

  private enum Drag {
    /// 用当前工具拖出新标注（画笔一路累点）
    case annotate(start: CGPoint)
    /// 拖动标注：original 是按下时的样子；before 是按下前的全部标注（松手记一步撤销）；copyOf 是 ⌥ 复制的原件
    case moveAnnotation(Annotation, start: CGPoint, before: [Annotation], copyOf: UUID?)
    case resizeAnnotation(Annotation, Annotation.Handle, before: [Annotation], offset: CGVector)
    /// 空格 + 拖动：平移画布（start 是按下时的点，窗口坐标）
    case pan(start: CGPoint)
    /// 拖裁剪框：按下时的框、按下的点、拖的是哪几条边（都没有 = 整个挪）
    case crop(original: CGRect, start: CGPoint, edges: CropEdges)
  }

  init(image: CGImage, scale: CGFloat) {
    self.image = image
    self.scale = scale
    overlay = AnnotationCanvas(image: image)
    super.init(
      frame: CGRect(
        x: 0, y: 0, width: CGFloat(image.width) / scale, height: CGFloat(image.height) / scale))
    overlay.frame = bounds
    overlay.autoresizingMask = [.width, .height]
    addSubview(overlay)
    cropLayer.frame = bounds
    cropLayer.autoresizingMask = [.width, .height]
    addSubview(cropLayer)
  }

  required init?(coder: NSCoder) { fatalError("init(coder:) has not been implemented") }

  override var isOpaque: Bool { true }
  override var acceptsFirstResponder: Bool { true }

  // 旁白：整块画布是一个分组，标签读长图多大、画了几条标注；换工具、收工具时另外播报（choose）
  override func isAccessibilityElement() -> Bool { true }
  override func accessibilityRole() -> NSAccessibility.Role? { .group }

  override func accessibilityLabel() -> String? {
    let count = annotations.count
    let (width, height) = (String(image.width), String(image.height))
    return count > 0
      ? String(localized: "截图，\(width) × \(height) 像素，\(count) 条标注")
      : String(localized: "截图，\(width) × \(height) 像素")
  }

  override func accessibilityHelp() -> String? {
    String(localized: "数字键 1 到 0 选标注工具，⌫ 删除选中的，⌘Z 撤销，↩ 拷贝")
  }
  override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }

  // MARK: 画面

  override func draw(_ dirtyRect: NSRect) {
    guard let context = NSGraphicsContext.current?.cgContext else { return }
    let pixels = Self.pixelRect(
      of: dirtyRect, in: bounds.size, pixels: CGSize(width: image.width, height: image.height))
    guard pixels.width >= 1, pixels.height >= 1, let crop = image.cropping(to: pixels) else {
      return
    }
    context.interpolationQuality = .medium
    context.draw(
      crop,
      in: Self.pointRect(
        of: pixels, in: bounds.size, pixels: CGSize(width: image.width, height: image.height)))
  }

  /// 脏区（点，原点在左下）→ 图里的像素矩形（原点在左上）：取整往外扩一像素，夹进图里。纯函数，配单测
  static func pixelRect(of dirty: CGRect, in size: CGSize, pixels: CGSize) -> CGRect {
    guard size.width > 0, size.height > 0 else { return .zero }
    let sx = pixels.width / size.width
    let sy = pixels.height / size.height
    let rect = CGRect(
      x: dirty.minX * sx, y: (size.height - dirty.maxY) * sy, width: dirty.width * sx,
      height: dirty.height * sy
    ).insetBy(dx: -1, dy: -1).integral
    return rect.intersection(CGRect(origin: .zero, size: pixels))
  }

  /// 像素矩形（原点在左上）→ 画在画布的哪儿（点，原点在左下）。纯函数，配单测
  static func pointRect(of pixels: CGRect, in size: CGSize, pixels total: CGSize) -> CGRect {
    guard total.width > 0, total.height > 0 else { return .zero }
    let sx = size.width / total.width
    let sy = size.height / total.height
    return CGRect(
      x: pixels.minX * sx, y: (total.height - pixels.maxY) * sy, width: pixels.width * sx,
      height: pixels.height * sy)
  }

  /// 标注层显示的：已有的（正在编辑的那条文字由输入框显示）+ 正在拖出来的
  private func syncAnnotations() {
    let editing = editor?.id
    var shown = annotations.filter { $0.id != editing }
    if let draft { shown.append(draft) }
    overlay.annotations = shown
    updateChrome()
    onState()
  }

  private func updateChrome() {
    overlay.chrome = (editor == nil ? selected : nil).map { ($0, zoom) }
  }

  // MARK: 标注

  private var selected: Annotation? {
    selectedAnnotation.flatMap { id in annotations.first { $0.id == id } }
  }

  /// 标注待在哪里面：裁剪框，没裁就是整张图（同截图遮罩的选区：外面不画，画到边停住）
  private var area: CGRect { crop ?? bounds }

  private func annotation(at point: CGPoint) -> Annotation? {
    Annotation.hit(in: annotations, at: point, area: area, selected: selectedAnnotation)
  }

  /// 按在选中标注的哪个手柄上（半径 7 内最近的；缩小看时按屏幕上的距离算，不然缩到一半手柄就点不中了）
  private func annotationHandle(at point: CGPoint) -> (
    annotation: Annotation, handle: Annotation.Handle, point: CGPoint
  )? {
    guard editor == nil, let selected else { return nil }
    let reach = 7 / max(zoom, 0.01)
    let distance = { (grip: (Annotation.Handle, CGPoint)) in
      hypot(grip.1.x - point.x, grip.1.y - point.y)
    }
    return selected.handles(zoom: zoom).filter { distance($0) <= reach }.min {
      distance($0) < distance($1)
    }
    .map { (selected, $0.0, $0.1) }
  }

  private func replace(_ annotation: Annotation) {
    guard let index = annotations.firstIndex(where: { $0.id == annotation.id }) else { return }
    annotations[index] = annotation
  }

  /// 复制一份（新 id，序号换成下一个号）
  private func duplicate(_ original: Annotation, offset: CGSize) -> Annotation {
    var copy = original.duplicated(offset: offset)
    if case .counter(_, let center) = copy.shape {
      copy.shape = .counter(Annotation.nextCounter(in: annotations), center: center)
    }
    return copy
  }

  /// 正拖着标注：撤销 / 重做 / 删除 / 复制 / 方向键都不响应（松手时按按下前的样子记一步撤销，中途改列表就对不上了）
  private var isDraggingAnnotation: Bool {
    switch drag {
    case .annotate?, .moveAnnotation?, .resizeAnnotation?: true
    default: false
    }
  }

  /// 改了标注就记一步撤销（没变不记）
  private func commit(_ next: [Annotation]) {
    guard next != annotations else { return }
    undoStack.append(annotations)
    redoStack = []
    annotations = next
  }

  /// 一次拖动松手时记一步撤销；没变不记
  private func recordUndo(from before: [Annotation]) {
    guard annotations != before else { return }
    undoStack.append(before)
    redoStack = []
    onState()
  }

  func undo() {
    guard !isDraggingAnnotation else { return }
    endEditing()
    guard let previous = undoStack.popLast() else { return NSSound.beep() }
    redoStack.append(annotations)
    annotations = previous
    if selected == nil { selectedAnnotation = nil }
  }

  func redo() {
    guard !isDraggingAnnotation else { return }
    endEditing()
    guard let next = redoStack.popLast() else { return NSSound.beep() }
    undoStack.append(annotations)
    annotations = next
    if selected == nil { selectedAnnotation = nil }
  }

  /// 再按一次同一个工具就收起；选上时读这个工具上次的样式
  func choose(_ next: Annotation.Tool?) {
    // 裁着时选了工具（⌘ 工具键、点工具栏）：先收下这个框
    finishCropping(apply: true)
    endEditing()
    pickingColor = false  // 换工具就不取色了
    let chosen = tool == next ? nil : next
    if let chosen { style = Annotation.Style.remembered(for: chosen, in: styleDefaults) }
    tool = chosen
    selectedAnnotation = nil
    refreshCursor()
    Island.announce(chosen.map { "\($0.title)工具" } ?? "已收起工具")
  }

  /// 托盘上点了吸管：下一下单击取那一点的颜色（拍板 O10）；Esc 取消。
  /// ponytail: 这里没有放大镜，按光标尖上的那个像素取；要准就照截图遮罩把放大镜搬过来
  private(set) var pickingColor = false

  func beginPickingColor() {
    guard drag == nil else { return }
    endEditing()
    pickingColor = true
    Island.announce("单击取色，Esc 取消")
    refreshCursor()
  }

  /// 图上 point（点坐标）那一个像素的颜色（0xRRGGBB）
  private func color(at point: CGPoint) -> Int? {
    let x = min(max(Int(point.x * scale), 0), image.width - 1)
    let y = min(max(Int((bounds.height - point.y) * scale), 0), image.height - 1)
    guard let hex = SelectionView.sample(image, x: x, y: y, size: 1)?.hex else { return nil }
    return Int(hex.dropFirst(), radix: 16)
  }

  /// 一键打码正在识字（这时不出图：AnnotateOverlay.emit 看它）
  private(set) var redacting = false

  /// 一键打码（拍板 C5，同截图遮罩）：只识窗口里看得见的那一段（长图最长 30000 像素，整张识一遍要好几秒），手机号、邮箱、
  /// 银行卡号、身份证号、密钥各加一块打码，一起记一步撤销。
  /// ponytail: 看不见的那几段要滚过去再点一次；要整张都找就把整张交给 OCR（它自己切段）
  func autoRedact() {
    guard drag == nil, editor == nil, !redacting else { return }
    let area = visibleRect.intersection(bounds)
    guard !area.isEmpty,
      let crop = image.cropping(
        to: RegionSelector.pixelRect(
          area, viewSize: bounds.size,
          imageSize: CGSize(width: image.width, height: image.height)))
    else { return }
    let style = shownStyle
    redacting = true
    Island.announce("正在找要打码的内容")
    Task { [weak self] in
      let boxes = await OCR.redactionBoxes(in: crop)
      // 正拖着标注就等松手再落（同截图遮罩）
      while self?.drag != nil { try? await Task.sleep(for: .milliseconds(50)) }
      guard let self else { return }
      redacting = false
      let areas = Redaction.areas(boxes ?? [], in: area, existing: annotations)
      guard !areas.isEmpty else {
        // 这扇遮罩没有顶部提示：同「再按一次 Esc」，提示音 + 旁白
        NSSound.beep()
        return Island.announce(boxes == nil ? "识字失败，没有打码" : "看得见的部分里没找到要打码的内容")
      }
      commit(annotations + areas.map { Annotation(shape: .mosaic($0), style: style) })
      selectedAnnotation = nil
      onState()
      Island.announce("已打码 \(areas.count) 处")
    }
  }

  /// 选中的序号编号加减 delta（记一步撤销）
  func renumberSelected(by delta: Int) {
    guard drag == nil, let number = selectedCounterNumber, let selected,
      let index = annotations.firstIndex(where: { $0.id == selected.id })
    else { return }
    var next = annotations
    next[index] = selected.renumbered(number + delta)
    commit(next)
    onState()
  }

  /// 改颜色 / 粗细 / 选项：作用于正在输入的文字、选中的标注或当前工具的新标注，并记成那个工具的样式
  /// live：「更多样式」的滑杆还拖着，同截图遮罩（SelectionView.applyStyle）
  func restyle(live: Bool = false, _ change: (inout Annotation.Style) -> Void) {
    if var editor {
      change(&editor.style)
      self.editor = editor
      apply(editor.style, to: editor.field)
      layoutEditor()
      if !live { remember(editor.style, for: .text) }
    } else if let id = selectedAnnotation,
      let index = annotations.firstIndex(where: { $0.id == id })
    {
      var next = annotations
      change(&next[index].style)
      if live {
        if styleBefore == nil { styleBefore = annotations }
        annotations = next
      } else {
        let before = styleBefore ?? annotations
        styleBefore = nil
        annotations = next
        recordUndo(from: before)
        let old = before.first { $0.id == id }?.style ?? next[index].style
        let tool = next[index].tool
        remember(
          next[index].style.remembered(after: old, for: tool, in: styleDefaults), for: tool)
      }
    } else if let tool {
      var changed = style
      change(&changed)
      if live { style = changed } else { remember(changed, for: tool) }
    }
    onState()
  }

  private func remember(_ changed: Annotation.Style, for owner: Annotation.Tool) {
    Annotation.Style.remember(changed, for: owner, in: styleDefaults)
    if owner == tool { style = changed }
  }

  func deleteSelected() {
    guard !isDraggingAnnotation, let id = selectedAnnotation else { return }
    selectedAnnotation = nil
    commit(annotations.filter { $0.id != id })
  }

  /// ⌘D：选中的标注复制一份，往右下偏 12（原点左下，y 是 −12），选中副本
  private func duplicateSelected() {
    guard !isDraggingAnnotation, let selected else { return }
    let copy = duplicate(selected, offset: CGSize(width: 12, height: -12)).kept(in: area)
    commit(annotations + [copy])
    selectedAnnotation = copy.id
  }

  /// 方向键微调选中的标注
  private func nudge(_ dx: CGFloat, _ dy: CGFloat) {
    guard !isDraggingAnnotation, let selected else { return NSSound.beep() }
    let before = annotations
    replace(selected.offset(by: CGSize(width: dx, height: dy)).kept(in: area))
    recordUndo(from: before)
  }

  /// 合成好的长图：没画标注就是原图（拍板 C2，很长的图重渲一张峰值内存翻倍）；有裁剪框就只渲框里那一块（不先渲整张再裁）
  func composed() -> CGImage {
    endEditing()
    if annotations.isEmpty { return cropPixels.flatMap { image.cropping(to: $0) } ?? image }
    let pixels = cropPixels ?? CGRect(x: 0, y: 0, width: image.width, height: image.height)
    return Annotation.render(annotations, over: image, pixelRect: pixels, viewSize: bounds.size)
      ?? image
  }

  /// 有没有裁（框不是整张）
  var isCropped: Bool { cropPixels != nil }

  /// 裁过时历史里存的那一份（X17）：裁好的原图、平移到它坐标里的标注（整个在框外的去掉）；没裁是 nil
  func croppedOriginal() -> (image: CGImage, annotations: [Annotation])? {
    guard let crop, let rect = cropPixels, let cut = image.cropping(to: rect) else { return nil }
    let moved = annotations.map { $0.offset(by: CGSize(width: -crop.minX, height: -crop.minY)) }
    let frame = CGRect(origin: .zero, size: crop.size)
    // 聚光灯整个在框外也留着：它压暗的是自己外面那一圈，出图那张是暗的，历史里要一样
    return (cut, moved.filter { $0.tool == .spotlight || $0.bounds.intersects(frame) })
  }

  /// 裁剪框在图里的像素矩形（原点左上）；不裁是 nil
  private var cropPixels: CGRect? {
    guard let crop, crop != bounds else { return nil }
    return Self.cropPixelRect(
      crop, in: bounds.size, pixels: CGSize(width: image.width, height: image.height))
  }

  /// 裁剪框（点，原点左下）→ 像素矩形（原点左上）：四舍五入到整像素、夹进图里（不像 pixelRect 往外扩一像素）。纯函数，配单测
  static func cropPixelRect(_ crop: CGRect, in size: CGSize, pixels: CGSize) -> CGRect? {
    guard size.width > 0, size.height > 0 else { return nil }
    let sx = pixels.width / size.width
    let sy = pixels.height / size.height
    let rect = CGRect(
      x: (crop.minX * sx).rounded(), y: ((size.height - crop.maxY) * sy).rounded(),
      width: (crop.width * sx).rounded(), height: (crop.height * sy).rounded()
    ).intersection(CGRect(origin: .zero, size: pixels))
    return rect.width >= 1 && rect.height >= 1 ? rect : nil
  }

  // MARK: 裁剪（X17）

  /// 裁剪框的哪几条边在被拖
  struct CropEdges: OptionSet {
    let rawValue: Int
    static let left = CropEdges(rawValue: 1)
    static let right = CropEdges(rawValue: 2)
    static let bottom = CropEdges(rawValue: 4)
    static let top = CropEdges(rawValue: 8)
  }

  /// X / 裁剪钮：进裁剪（收起工具和输入中的文字）；已经在裁就收下
  func toggleCropping() {
    if isCropping { return finishCropping(apply: true) }
    endEditing()
    if tool != nil { choose(nil) }
    pickingColor = false
    selectedAnnotation = nil
    cropBefore = crop
    if crop == nil { crop = bounds }
    isCropping = true
    Island.announce("裁剪：拖边框或手柄调整，↩ 完成，Esc 取消")
  }

  #if DEBUG
    /// 截图自检直接摆一个框
    func setCropForSnapshot(_ rect: CGRect) { crop = rect }
  #endif

  /// ↩ / 再按 X 收下（框就是整张时等于不裁）；Esc 退回进来之前的样子
  func finishCropping(apply: Bool) {
    guard isCropping else { return }
    // 拖着框时按了 ↩ / Esc：这一下拖动到此为止
    if case .crop? = drag { drag = nil }
    if !apply { crop = cropBefore }
    if let crop, crop.size.width >= bounds.width - 0.5, crop.size.height >= bounds.height - 0.5 {
      self.crop = nil
    }
    isCropping = false
    onState()
  }

  private func syncCrop() {
    // 框外的标注不画；正调着框时照旧全画（压暗着，好对着它们挑范围），拖一步也不用重画标注
    overlay.selection = isCropping ? nil : crop
    cropLayer.crop = crop
    cropLayer.isActive = isCropping
    cropLayer.zoom = zoom
  }

  /// 按在裁剪框的哪儿：边（离边 8 个屏幕点以内）、框里（整个挪）、框外（nil：拖一个新的）
  private func cropEdges(at point: CGPoint) -> CropEdges? {
    guard let crop else { return nil }
    let reach = 8 / max(zoom, 0.01)
    let outer = crop.insetBy(dx: -reach, dy: -reach)
    guard outer.contains(point) else { return nil }
    var edges: CropEdges = []
    if abs(point.x - crop.minX) <= reach { edges.insert(.left) }
    if abs(point.x - crop.maxX) <= reach { edges.insert(.right) }
    if abs(point.y - crop.minY) <= reach { edges.insert(.bottom) }
    if abs(point.y - crop.maxY) <= reach { edges.insert(.top) }
    return edges
  }

  /// 拖裁剪框到 point（纯函数，配单测）：拖边改那几条边，空 = 整个挪；夹在图里、至少 minCrop 那么大
  static func dragCrop(
    _ original: CGRect, edges: CropEdges, from start: CGPoint, to point: CGPoint,
    in bounds: CGRect
  ) -> CGRect {
    let dx = point.x - start.x
    let dy = point.y - start.y
    guard !edges.isEmpty else {
      let x = min(max(original.minX + dx, bounds.minX), bounds.maxX - original.width)
      let y = min(max(original.minY + dy, bounds.minY), bounds.maxY - original.height)
      return CGRect(x: x, y: y, width: original.width, height: original.height)
    }
    var (minX, maxX, minY, maxY) = (original.minX, original.maxX, original.minY, original.maxY)
    if edges.contains(.left) { minX = min(max(minX + dx, bounds.minX), maxX - minCrop) }
    if edges.contains(.right) { maxX = max(min(maxX + dx, bounds.maxX), minX + minCrop) }
    if edges.contains(.bottom) { minY = min(max(minY + dy, bounds.minY), maxY - minCrop) }
    if edges.contains(.top) { maxY = max(min(maxY + dy, bounds.maxY), minY + minCrop) }
    return CGRect(x: minX, y: minY, width: maxX - minX, height: maxY - minY)
  }

  /// 裁剪框最小多大（点）
  static let minCrop: CGFloat = 16

  // MARK: 文字

  /// 在 origin（文字左上角）开始输入；existing 是双击的已有文字标注
  func beginEditing(at origin: CGPoint, existing: Annotation? = nil) {
    endEditing()
    let field = EditorField(frame: .zero)
    field.isRichText = false
    field.drawsBackground = false
    field.allowsUndo = true
    field.textContainerInset = .zero
    field.textContainer?.lineFragmentPadding = 0
    field.isHorizontallyResizable = true
    field.isVerticallyResizable = true
    field.textContainer?.widthTracksTextView = false
    field.textContainer?.heightTracksTextView = false
    field.textContainer?.containerSize = CGSize(
      width: CGFloat.greatestFiniteMagnitude, height: .greatestFiniteMagnitude)
    field.wantsLayer = true
    field.selectedTextAttributes = [.backgroundColor: Style.Shot.accent.withAlphaComponent(0.4)]
    field.delegate = self
    let style = existing?.style ?? self.style
    apply(style, to: field)
    if case .text(let string, _)? = existing?.shape { field.string = string }
    editor = Editor(field: field, id: existing?.id, origin: origin, style: style)
    addSubview(field)
    layoutEditor()
    window?.makeFirstResponder(field)
    if existing != nil { field.selectAll(nil) }
    selectedAnnotation = existing?.id
    syncAnnotations()
  }

  /// 收下输入的文字（空的就不要 / 删掉原来那条），记一步撤销
  @discardableResult func endEditing() -> Bool {
    guard let editor else { return false }
    self.editor = nil
    let text = editor.field.string
    // 先把键盘还给自己再拿掉输入框：拿掉之后第一响应者会落到窗口上，单键快捷键就都失灵了
    if window?.firstResponder === editor.field { window?.makeFirstResponder(self) }
    editor.field.removeFromSuperview()
    var next = annotations
    var chosen = editor.id
    let index = editor.id.flatMap { id in next.firstIndex { $0.id == id } }
    if text.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty {
      if let index { next.remove(at: index) }
    } else if let index {
      next[index].shape = .text(text, origin: editor.origin)
      next[index].style = editor.style
    } else {
      let added = Annotation(shape: .text(text, origin: editor.origin), style: editor.style)
      next.append(added)
      chosen = added.id
    }
    commit(next)
    selectedAnnotation = next.contains { $0.id == chosen } ? chosen : nil
    syncAnnotations()
    return true
  }

  /// 输入框里的文字和收下后画出来的一样（同遮罩里的 apply）
  private func apply(_ style: Annotation.Style, to field: EditorField) {
    let plate = style.option == 2
    let ink = plate ? style.ink : style.paint
    field.font = Annotation.font(size: style.textSize)
    field.textColor = ink
    field.alphaValue = max(style.alpha(for: .text), 0.3)  // 太淡了看不见光标在哪
    field.insertionPointColor = Style.Shot.accent
    field.ringRadius = plate ? 6 : 3
    let shadow = style.option == 0 ? Annotation.textShadow : nil
    let all = NSRange(location: 0, length: field.textStorage?.length ?? 0)
    field.typingAttributes[.shadow] = shadow
    if let shadow {
      field.textStorage?.addAttribute(.shadow, value: shadow, range: all)
    } else {
      field.textStorage?.removeAttribute(.shadow, range: all)
    }
    field.outline = style.option == 1 ? Annotation.outlineAttributes(style) : nil
    guard let layer = field.layer else { return }
    layer.backgroundColor = plate ? style.paint.cgColor : nil
    layer.cornerRadius = plate ? 6 : 0
    layer.shadowColor = NSColor.black.cgColor
    layer.shadowOffset = .zero
    layer.shadowRadius = 1.5
    layer.shadowOpacity = plate ? 0.28 : 0
  }

  private func layoutEditor() {
    guard let editor else { return }
    let frame = Annotation.textFrame(
      editor.field.string, origin: editor.origin, size: editor.style.textSize)
    let pad = editor.style.option == 2 ? Annotation.platePadding : CGSize(width: 3, height: 3)
    if editor.field.textContainerInset != pad { editor.field.textContainerInset = pad }
    editor.field.frame = frame.insetBy(dx: -pad.width, dy: -pad.height)
    if editor.field.outline != nil { editor.field.needsDisplay = true }
  }

  func textDidChange(_ notification: Notification) { layoutEditor() }

  /// 输入法组字（marked text）不走 textDidChange，但每次都会动选区：跟着改大小
  func textViewDidChangeSelection(_ notification: Notification) { layoutEditor() }

  func undoManager(for view: NSTextView) -> UndoManager? { editor?.undo }

  /// Esc 收下文字（输入法组字时 Esc 先给输入法，不会走到这里）；↩ 换行
  func textView(_ textView: NSTextView, doCommandBy selector: Selector) -> Bool {
    guard selector == #selector(NSResponder.cancelOperation(_:)) else { return false }
    endEditing()
    return true
  }

  // MARK: 鼠标

  override func updateTrackingAreas() {
    super.updateTrackingAreas()
    trackingAreas.forEach(removeTrackingArea)
    addTrackingArea(
      NSTrackingArea(
        rect: .zero,
        options: [.mouseMoved, .mouseEnteredAndExited, .activeInKeyWindow, .inVisibleRect],
        owner: self))
  }

  override func mouseMoved(with event: NSEvent) {
    mouse = convert(event.locationInWindow, from: nil)
    modifiers = event.modifierFlags
    refreshCursor()
  }

  override func mouseExited(with event: NSEvent) {
    mouse = nil
    NSCursor.arrow.set()
  }

  override func mouseDown(with event: NSEvent) {
    let point = convert(event.locationInWindow, from: nil)
    mouse = point
    modifiers = event.modifierFlags
    window?.makeFirstResponder(self)
    let pressedBend = bendPressed
    bendPressed = nil
    doubleClick = nil
    // 空格 + 拖动：平移画布（同框选里按空格平移选区）
    if isSpaceDown {
      NSCursor.closedHand.set()
      drag = .pan(start: event.locationInWindow)
      return
    }
    // 裁剪（X17）：拖边 / 框里挪；框外按下就从这一点拖一个新框
    if isCropping {
      let clamped = CGPoint(
        x: min(max(point.x, bounds.minX), bounds.maxX),
        y: min(max(point.y, bounds.minY), bounds.maxY))
      if let edges = cropEdges(at: point), let crop {
        drag = .crop(original: crop, start: point, edges: edges)
      } else {
        let fresh = CGRect(origin: clamped, size: .zero)
        cropAtPress = crop
        crop = fresh
        drag = .crop(original: fresh, start: clamped, edges: [.right, .top])
      }
      return
    }
    if pickingColor {
      pickingColor = false
      if let rgb = color(at: point) {
        restyle { $0.custom = rgb }
        Island.announce("已取色 \(String(format: "#%06X", rgb))")
      }
      return refreshCursor()
    }
    // 在输入文字时点了输入框外面：先把文字收下，这一下不做别的
    if endEditing() { return }
    // 双击箭头 / 直线的弯曲手柄：拉直（第一下也得按在它上面）
    let grip = annotationHandle(at: point)
    let hit = annotation(at: point)
    // 连击的第二下：松手时没拖开才算双击（同截图框选的 Drag.doublePress）
    if event.clickCount == 2 {
      if let grip, grip.handle == .bend, grip.annotation.id == pressedBend {
        let straight = grip.annotation.straightened
        doubleClick = (
          point,
          { [unowned self] in commit(annotations.map { $0.id == straight.id ? straight : $0 }) }
        )
      } else if let hit, case .text(_, let origin) = hit.shape {
        doubleClick = (point, { [unowned self] in beginEditing(at: origin, existing: hit) })
      }
    }
    // 优先级：选中标注的手柄 → 标注本体 → 工具作画 → 空白（取消选中）
    if let grip {
      if grip.handle == .bend { bendPressed = grip.annotation.id }
      let segment = [Annotation.Handle.start, .end, .bend].contains(grip.handle)
      drag = .resizeAnnotation(
        grip.annotation, grip.handle, before: annotations,
        offset: segment
          ? CGVector(dx: grip.point.x - point.x, dy: grip.point.y - point.y) : .zero)
      return
    }
    if let hit {
      // ⌥：先复制一份（序号换下一个号）放在最上面，拖的是副本，光标带 +
      let before = annotations
      let copies = modifiers.contains(.option) && doubleClick == nil
      let target = copies ? duplicate(hit, offset: .zero) : hit
      if target.id != hit.id { annotations.append(target) }
      selectedAnnotation = target.id
      (target.id == hit.id ? NSCursor.closedHand : .dragCopy).set()
      drag = .moveAnnotation(
        target, start: point, before: before, copyOf: target.id == hit.id ? nil : hit.id)
      return
    }
    selectedAnnotation = nil
    guard let tool, area.contains(point) else { return }
    switch tool {
    case .text:
      beginEditing(at: point)
    case .counter:
      // 单击放一个序号（编号自动 +1）并选中；按着拖就是挪它，松手一共记一步撤销
      let before = annotations
      let counter = Annotation.counter(at: point, style: style, in: annotations, area: area)
      annotations.append(counter)
      selectedAnnotation = counter.id
      drag = .moveAnnotation(counter, start: point, before: before, copyOf: nil)
    default:
      textRow =
        tool == .highlighter ? TextRow.at(point, in: image, viewSize: bounds.size) : nil
      drag = .annotate(start: point)
    }
  }

  override func mouseDragged(with event: NSEvent) {
    let point = convert(event.locationInWindow, from: nil)
    mouse = point
    modifiers = event.modifierFlags
    dragPoint = point
    if case .pan(let start)? = drag {
      guard let clip = enclosingScrollView?.contentView else { return }
      let delta = CGPoint(
        x: start.x - event.locationInWindow.x, y: start.y - event.locationInWindow.y)
      clip.scroll(
        to: CGPoint(
          x: clip.bounds.origin.x + delta.x / max(zoom, 0.01),
          y: clip.bounds.origin.y + delta.y / max(zoom, 0.01)))
      enclosingScrollView?.reflectScrolledClipView(clip)
      drag = .pan(start: event.locationInWindow)
      return
    }
    if case .crop(let original, let start, let edges)? = drag {
      autoscroll(with: event)
      // 框外拖新框：往哪边拖都行（拖过起点就翻过来）
      if original.size == .zero {
        let end = CGPoint(
          x: min(max(point.x, bounds.minX), bounds.maxX),
          y: min(max(point.y, bounds.minY), bounds.maxY))
        crop = CGRect(
          x: min(start.x, end.x), y: min(start.y, end.y), width: abs(end.x - start.x),
          height: abs(end.y - start.y))
      } else {
        crop = Self.dragCrop(original, edges: edges, from: start, to: point, in: bounds)
      }
      return
    }
    guard isDraggingAnnotation else { return }
    if let start = doubleClick?.start {
      guard hypot(point.x - start.x, point.y - start.y) * zoom >= 3 else { return }
      doubleClick = nil
    }
    // 画到窗口边上时跟着滚（拍板 B3）。ponytail: 用系统的自动滚动（拖出可见区才滚），没有自己做提前量
    autoscroll(with: event)
    dragAnnotation(to: point)
  }

  /// 画标注、拖标注、拖手柄跟到 point。⇧：正方形 / 正圆 / 45° 线，拖矩形类的角时保持原比例，拖本体时锁轴；
  /// ⌥：矩形类从中心画 / 改大小。到裁剪框 / 图的边就停住，同截图遮罩
  private func dragAnnotation(to point: CGPoint) {
    let constrained = modifiers.contains(.shift)
    switch drag {
    case .annotate(let start)?:
      guard let tool else { return }
      // 荧光笔落在一行字上：横着贴住这行、高度跟着字（2026-12-30）；拖离这行、按住 ⌥ 照旧随手画
      if tool == .highlighter, !modifiers.contains(.option),
        var mark = textRow?.mark(from: start, to: point, style: style, in: area)
      {
        mark.id = draft?.id ?? mark.id
        draft = mark
        return
      }
      guard tool == .pen else {
        guard
          let shape = Annotation.shape(
            for: tool, from: start, to: point, constrained: constrained,
            fromCenter: modifiers.contains(.option),
            within: Annotation.room(for: tool, style: style, in: area))
        else { return }
        draft = Annotation(id: draft?.id ?? UUID(), shape: shape, style: style)
        return
      }
      // 画笔：一路累点，离上一个点不到 1.5 点的不要
      var points = [start]
      if case .pen(let drawn)? = draft?.shape { points = drawn }
      if let last = points.last, hypot(point.x - last.x, point.y - last.y) < 1.5 { return }
      draft = Annotation(id: draft?.id ?? UUID(), shape: .pen(points + [point]), style: style)
    case .moveAnnotation(let original, let start, _, let copyOf)?:
      (copyOf == nil ? NSCursor.closedHand : .dragCopy).set()
      var delta = CGSize(width: point.x - start.x, height: point.y - start.y)
      if constrained {
        if abs(delta.width) > abs(delta.height) { delta.height = 0 } else { delta.width = 0 }
      }
      replace(original.offset(by: delta).kept(in: area))
    case .resizeAnnotation(let original, let handle, _, let offset)?:
      let target = CGPoint(x: point.x + offset.dx, y: point.y + offset.dy)
      replace(
        original.resized(
          handle, to: target, constrained: constrained, fromCenter: modifiers.contains(.option),
          within: area))
    default:
      break
    }
  }

  override func mouseUp(with event: NSEvent) {
    let finished = drag
    dragPoint = nil
    drag = nil
    if let doubleClick {
      self.doubleClick = nil
      doubleClick.action()
      return refreshCursor()
    }
    switch finished {
    case .annotate?:
      let drawn = draft
      draft = nil
      // 画完自动选中（工具保持）：接着就能改样式、拖手柄
      if let drawn, drawn.isMeaningful {
        commit(annotations + [drawn])
        selectedAnnotation = drawn.id
      }
    case .moveAnnotation(let moved, _, let before, let source)?:
      // ⌥ 单击没拖开：不留一份叠在原处、看不出来的副本
      if let source, annotations.contains(moved) {
        annotations = before
        selectedAnnotation = source
      } else {
        recordUndo(from: before)
      }
    case .resizeAnnotation(let original, _, let before, _)?:
      // 两端拖到叠在一起、看不出来了：算误操作，恢复原样
      if annotations.first(where: { $0.id == original.id })?.isMeaningful == false {
        replace(original)
      }
      recordUndo(from: before)
    case .crop(let original, _, _)?:
      // 拖出来的新框太小（单击了一下）：退回按下之前的框
      if let crop, crop.width < Self.minCrop || crop.height < Self.minCrop {
        self.crop = original.size == .zero ? (cropAtPress ?? bounds) : original
      }
    case .pan?, nil:
      break
    }
    refreshCursor()
  }

  /// 光标只能手动设：状态一变就按鼠标当前位置重设
  private func refreshCursor() {
    guard let point = mouse else { return }
    if isSpaceDown { return NSCursor.openHand.set() }
    if pickingColor { return NSCursor.crosshair.set() }
    if isCropping {
      guard let edges = cropEdges(at: point) else { return NSCursor.crosshair.set() }
      if edges.isEmpty { return NSCursor.openHand.set() }
      let horizontal = !edges.isDisjoint(with: [.left, .right])
      let vertical = !edges.isDisjoint(with: [.top, .bottom])
      return
        (horizontal && vertical
        ? NSCursor.crosshair : horizontal ? .resizeLeftRight : .resizeUpDown).set()
    }
    if let editor {
      return (editor.field.frame.contains(point) ? NSCursor.iBeam : NSCursor.arrow).set()
    }
    if let grip = annotationHandle(at: point) { return Self.cursor(for: grip.handle).set() }
    if annotation(at: point) != nil { return NSCursor.openHand.set() }
    if tool == .highlighter {
      // 落笔前光标就是这一笔的高：在一行字上时跟着字
      let height =
        TextRow.at(point, in: image, viewSize: bounds.size)?.height ?? style.highlighterHeight
      let zoom = enclosingScrollView?.magnification ?? 1
      return TextRow.cursor(height: height * zoom, color: style.paint).set()
    }
    (tool == .text ? NSCursor.iBeam : tool == nil ? .arrow : .crosshair).set()
  }

  /// 标注手柄上的光标：同截图遮罩（矩形类的角、边中点是缩放光标，线类两端和弯曲手柄是手指）
  private static func cursor(for handle: Annotation.Handle) -> NSCursor {
    SelectionView.cursor(for: handle)
  }

  // MARK: 键盘

  override func keyDown(with event: NSEvent) {
    let code = Int(event.keyCode)
    if code == kVK_Space {
      if !event.isARepeat {
        isSpaceDown = true
        refreshCursor()
      }
      return
    }
    // 裁剪（X17）：↩ 收下、Esc 退回，别的键（工具、方向键）这时不认
    if isCropping {
      switch code {
      case kVK_Return, kVK_ANSI_KeypadEnter: return finishCropping(apply: true)
      case kVK_Escape: return finishCropping(apply: false)
      default:
        if ShotKey.matching(event) == .crop { return toggleCropping() }
        return
      }
    }
    if ShotKey.matching(event) == .crop { return toggleCropping() }
    // 十种工具照截图时的快捷键（ShotKeys，能改，再按一次收起）
    if let tool = ShotKey.matching(event)?.tool { return choose(tool) }
    let flags = event.modifierFlags.intersection([.command, .control, .option])
    let step: CGFloat = event.modifierFlags.contains(.shift) ? 10 : 1
    guard flags.isEmpty else { return super.keyDown(with: event) }
    switch code {
    case kVK_Escape:
      // 取色 → 收下输入中的文字 → 收起工具 → 取消选中；都没有就交给窗口（关掉）
      if pickingColor {
        pickingColor = false
        return refreshCursor()
      }
      if endEditing() { return }
      if tool != nil { return choose(nil) }
      if selectedAnnotation != nil {
        selectedAnnotation = nil
        return
      }
      super.keyDown(with: event)
    case kVK_Delete, kVK_ForwardDelete: deleteSelected()
    case kVK_LeftArrow: nudge(-step, 0)
    case kVK_RightArrow: nudge(step, 0)
    case kVK_UpArrow: nudge(0, step)
    case kVK_DownArrow: nudge(0, -step)
    default: super.keyDown(with: event)
    }
  }

  override func keyUp(with event: NSEvent) {
    if Int(event.keyCode) == kVK_Space {
      isSpaceDown = false
      refreshCursor()
    } else {
      super.keyUp(with: event)
    }
  }

  override func performKeyEquivalent(with event: NSEvent) -> Bool {
    let flags = event.modifierFlags.intersection([.command, .control, .option, .shift])
    // 撤销、重做和带 ⌘ 的工具键照截图时的快捷键（ShotKeys）；⌘D 复制标注固定
    switch ShotKey.matching(event) {
    case .undo?: undo()
    case .redo?: redo()
    case let key? where key.tool != nil: choose(key.tool)
    default:
      guard event.typedKeyCode == kVK_ANSI_D, flags == .command else {
        return super.performKeyEquivalent(with: event)
      }
      duplicateSelected()
    }
    return true
  }

  /// 修饰键按下 / 松开：画 / 拖标注途中按上次的鼠标位置重算（⇧ 立刻生效）
  override func flagsChanged(with event: NSEvent) {
    modifiers = event.modifierFlags
    if let dragPoint, isDraggingAnnotation { dragAnnotation(to: dragPoint) }
    super.flagsChanged(with: event)
  }
}

/// 裁剪框那一层（X17）：框外压暗；调着的时候加白边框和八个手柄（线宽、手柄按缩放补偿）。不接鼠标
final class CropLayerView: NSView {
  var crop: CGRect? { didSet { needsDisplay = true } }
  var isActive = false { didSet { needsDisplay = true } }
  var zoom: CGFloat = 1 { didSet { if isActive { needsDisplay = true } } }

  override func hitTest(_ point: NSPoint) -> NSView? { nil }

  override func draw(_ dirtyRect: NSRect) {
    guard let crop else { return }
    // 框外一圈：要画的那块挖掉框（奇偶规则；框先裁进这一块，不然框伸出去的部分会被当成「框外」反着涂）
    let shade = NSBezierPath(rect: dirtyRect)
    let hole = crop.intersection(dirtyRect)
    if !hole.isNull { shade.append(NSBezierPath(rect: hole)) }
    shade.windingRule = .evenOdd
    NSColor.black.withAlphaComponent(isActive ? 0.5 : 0.65).setFill()
    shade.fill()
    guard isActive else { return }
    let width = 1.5 / max(zoom, 0.01)
    NSColor.white.setStroke()
    let frame = NSBezierPath(rect: crop.insetBy(dx: width / 2, dy: width / 2))
    frame.lineWidth = width
    frame.stroke()
    let side = 8 / max(zoom, 0.01)
    NSColor.white.setFill()
    for x in [crop.minX, crop.midX, crop.maxX] {
      for y in [crop.minY, crop.midY, crop.maxY] where x != crop.midX || y != crop.midY {
        NSBezierPath(rect: CGRect(x: x - side / 2, y: y - side / 2, width: side, height: side))
          .fill()
      }
    }
  }
}
