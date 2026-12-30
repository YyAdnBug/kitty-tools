// 框选会话：每块冻结了的屏幕盖一个全屏遮罩（SelectionOverlay）画冻结帧，选区只在一块屏上（「只冻结鼠标所在的屏幕」
// 开着时只有一块，别的屏照常显示、还没框选时点它就收起）。两种用法：
// - 截图翻译 / 识字 select：拖动框选（⇧ 正方形、⌥ 从中心、空格平移、吸附窗口边），松手确认，Esc / 右键取消；
// - 截图 capture：悬停高亮窗口，或窗口里指针下的元素（设置 › 截图开着、有辅助功能授权时：滚轮换大小、Tab 只认窗口，
//   ElementFinder）/ 单击截下那一块、确认后可调整选区和标注，↩ 复制、⌘S 保存、⇧⌘S 另存为、T 钉图、
//   S 长截图、工具栏识字 / 翻译，C 复制放大镜中心的色值，D 选中上次的区域；⌥S 盖回截图的截图翻译（autoTranslate）
//   也走它，悬停、认元素同截图，框完松手 / 单击选中就直接翻；
// - 录屏 record：框选同截图（悬停、单击窗口 / 整屏、调整、尺寸胶囊、D），没有标注和出图键，↩ / 双击 / 录制条的 ● 交回选区；
//   截图调整时按 R / 工具栏「录屏」也会切到它（选区不变，录屏第 2 批）。
// 遮罩是不激活前台的 NSPanel（和 OverlayPanel 一样不抢前台 App），会话结束立即 orderOut 释放，不常驻
// （全屏窗口的 backing store 是内存大头）。画面与交互在 SelectionView。

import AppKit

enum RegionSelector {
  /// 选区短边小于这个（点）当作误触：回到待选状态，不确认
  static let minimumSide: CGFloat = 8

  enum Action {
    case copy, save, saveAs, pin
    /// 识字并复制（识别的是打码后的合成图）
    case recognize
    case translate
  }

  struct Capture {
    /// 选区的像素图（截图模式下是画上标注的合成图，不再引用整屏冻结帧）
    let image: CGImage
    /// 选区（点，AppKit 全局坐标）
    let frame: CGRect
    /// 截图翻译 / 识字只取图，不看它
    let action: Action
    /// 没画标注的那一张（和 image 一样是裁好的选区；没画标注时就是 image 本身）：
    /// 截图历史存它 + 标注另存，才能回头接着改（2026-10-26 拍板 A1）
    var original: CGImage?
    /// 画了哪些标注，坐标已经挪成「相对这张图的左下角」（历史和标注窗口按它摆）
    var annotations: [Annotation] = []
    /// 单击选中的整扇窗口（第五轮体检 N1，设置开着「窗口截图带阴影」、选区没再动过、按的是拷贝 / 存储 / 另存为 / 钉图）：
    /// 交出时已经开始单独截它，出图前 WindowShot.dress 换成透明圆角带阴影的那一张；nil = 照旧是上面这张矩形裁切
    var window: WindowShot.Pending?
    /// 已经换成了透明圆角带阴影的窗口截图（钉图不套圆角和描边、记进历史时带上这个标记）
    var isWindow = false
    /// 拷贝完贴进哪个 App（bundle id，ShotPaste）；nil = 只拷贝
    var pasteInto: String?
    /// 识字：不拷贝，打开对照原图改字的窗口（TextProofWindow）
    var proofreads = false

    /// 像素 / 点
    var scale: CGFloat { frame.width > 0 ? CGFloat(image.width) / frame.width : 1 }
  }

  enum Outcome {
    case capture(Capture)
    /// 放大镜中心像素的色值（#RRGGBB，sRGB）
    case color(String)
    /// 长截图：只带选区（点，AppKit 全局坐标），不裁图（裁出的图会拖住整屏冻结帧直到长截图结束）
    case scroll(CGRect)
    /// 录屏：只带选区（点，AppKit 全局坐标，同 scroll）；整屏 = 那块屏的 frame。barCorner：拖过的录制条的右下角
    /// （全局坐标），录制 HUD 接在那里；没拖过 nil
    case record(CGRect, barCorner: CGPoint? = nil)
    /// 在图上选字拷走的字（SelectionView+PickText）和选区（点，AppKit 全局坐标：记成上次区域，同识字并拷贝）
    case text(String, frame: CGRect)
  }

  /// 截图翻译 / 识字：在冻结帧上框选，松手返回裁好的图和选区（截图翻译的浮窗「盖回原图」要钉回原处）；取消返回 nil。
  /// hint 是屏幕上方的提示
  static func select(_ shots: [ScreenCapture.Shot], hint: String) async -> Capture? {
    guard case .capture(let capture)? = await run(shots, SelectionSession(mode: .quick, hint: hint))
    else { return nil }
    return capture
  }

  /// 截图：lastRegion 是上次截图的区域（全局坐标，D 键选中）；preselect 时一开始就选中它（⌥X 截上次区域）；
  /// recordingBlocker 见 SelectionSession
  static func capture(
    _ shots: [ScreenCapture.Shot], lastRegion: CGRect?, preselect: Bool,
    autoTranslate: Bool = false, autoScroll: Bool = false,
    recordingBlocker: @escaping () -> (title: String, detail: String)? = { nil },
    translate: ScreenshotOverlay.Translate? = nil,
    translateServices: @escaping () -> [TranslateService] = { [] },
    camera: RecordCamera? = nil
  ) async -> Outcome? {
    let session = SelectionSession(mode: .capture, lastRegion: lastRegion)
    session.camera = camera
    // ⌥S 盖回截图的截图翻译（autoTranslate）也认元素（2026-11-16 用户：悬停框出那一块、单击就翻它，同截图）。
    // 拍板 C3「截图翻译不加」说的是没有悬停的那条（select），这条本来就有窗口悬停
    session.findsElements = SelectionSession.elementsAllowed
    session.wakesWebContent = session.findsElements && SelectionSession.webElementsAllowed
    session.preselectsLastRegion = preselect
    session.recordingBlocker = recordingBlocker
    session.translate = translate
    session.translateServices = translateServices
    session.autoTranslates = autoTranslate
    session.autoScrolls = autoScroll
    return await run(shots, session)
  }

  /// 录屏：框选同截图（lastRegion 是上次录的区域，D 键选中），交回 .record(选区)；C 复制色值时交回 .color，取消 nil。
  /// camera：录制条上开着摄像头时跟着选区的小窗
  static func record(
    _ shots: [ScreenCapture.Shot], lastRegion: CGRect?, camera: RecordCamera? = nil
  ) async -> Outcome? {
    let session = SelectionSession(mode: .record, lastRegion: lastRegion)
    session.camera = camera
    session.findsElements = SelectionSession.elementsAllowed
    session.wakesWebContent = session.findsElements && SelectionSession.webElementsAllowed
    return await run(shots, session)
  }

  private static func run(_ shots: [ScreenCapture.Shot], _ session: SelectionSession) async
    -> Outcome?
  {
    await withCheckedContinuation { session.start(shots, continuation: $0) }
  }

  // MARK: 几何（纯函数，配单测）

  /// 视图里的选区（点，原点左下）→ 图里的像素矩形（原点左上），取整并夹在图内
  static func pixelRect(_ selection: CGRect, viewSize: CGSize, imageSize: CGSize) -> CGRect {
    let scaleX = imageSize.width / viewSize.width
    let scaleY = imageSize.height / viewSize.height
    let rect = CGRect(
      x: selection.minX * scaleX, y: (viewSize.height - selection.maxY) * scaleY,
      width: selection.width * scaleX, height: selection.height * scaleY
    ).integral
    return rect.intersection(CGRect(origin: .zero, size: imageSize))
  }

  /// 视图里的一块 → 截下来那块图（pixels 是 pixelRect 给的）里的像素，原点左下；不在图里的是 nil
  static func cropRect(
    _ rect: CGRect, in pixels: CGRect, viewSize: CGSize, imageSize: CGSize
  ) -> CGRect? {
    let scaleX = imageSize.width / viewSize.width
    let scaleY = imageSize.height / viewSize.height
    let inside = CGRect(
      x: rect.minX * scaleX - pixels.minX,
      y: rect.minY * scaleY - (imageSize.height - pixels.maxY),
      width: rect.width * scaleX, height: rect.height * scaleY
    ).intersection(CGRect(origin: .zero, size: pixels.size))
    return inside.isEmpty ? nil : inside
  }

  /// cropRect 倒过来：截下来那块图里的像素（原点左下）→ 视图里的一块
  static func viewRect(
    _ rect: CGRect, in pixels: CGRect, viewSize: CGSize, imageSize: CGSize
  ) -> CGRect {
    let scaleX = imageSize.width / viewSize.width
    let scaleY = imageSize.height / viewSize.height
    return CGRect(
      x: (rect.minX + pixels.minX) / scaleX,
      y: (rect.minY + imageSize.height - pixels.maxY) / scaleY,
      width: rect.width / scaleX, height: rect.height / scaleY)
  }

  /// 选区的 8 个调整手柄（四个角在前：选区很小时点中的优先算角）
  enum Handle: CaseIterable {
    case bottomLeft, bottomRight, topRight, topLeft, bottom, right, top, left

    /// 这个手柄拖动的是哪几条边
    var movesMinX: Bool { [.bottomLeft, .topLeft, .left].contains(self) }
    var movesMaxX: Bool { [.bottomRight, .topRight, .right].contains(self) }
    var movesMinY: Bool { [.bottomLeft, .bottom, .bottomRight].contains(self) }
    var movesMaxY: Bool { [.topLeft, .top, .topRight].contains(self) }

    func point(in rect: CGRect) -> CGPoint {
      CGPoint(
        x: movesMinX ? rect.minX : movesMaxX ? rect.maxX : rect.midX,
        y: movesMinY ? rect.minY : movesMaxY ? rect.maxY : rect.midY)
    }

    /// 横、竖各靠哪一侧（-1 小的那条边、1 大的那条边、0 都不靠）；两个都是 0 时没有手柄
    init?(x: Int, y: Int) {
      switch (x, y) {
      case (-1, -1): self = .bottomLeft
      case (1, -1): self = .bottomRight
      case (1, 1): self = .topRight
      case (-1, 1): self = .topLeft
      case (0, -1): self = .bottom
      case (0, 1): self = .top
      case (-1, 0): self = .left
      case (1, 0): self = .right
      default: return nil
      }
    }

    /// 拖动中实际在动的边 / 角：拖过对边后选区翻了过去，动的是另一侧（加粗的边、放大的手柄跟着走）。
    /// 只看这个手柄管的方向，按拖动点在选区中线的哪一侧定
    func facing(_ point: CGPoint, in rect: CGRect) -> Handle {
      let x = movesMinX || movesMaxX ? (point.x < rect.midX ? -1 : 1) : 0
      let y = movesMinY || movesMaxY ? (point.y < rect.midY ? -1 : 1) : 0
      return Handle(x: x, y: y) ?? self
    }
  }

  /// 点中的手柄：整条边都能拖（系统截屏、CleanShot 的习惯），不只是 8 个手柄点。每条边一条带：边外 tolerance、
  /// 边内 inner（默认同 tolerance；选区很小时调用方缩小它，中间还能拖着平移），横竖两条带交叠处是角
  static func handle(
    at point: CGPoint, in rect: CGRect, tolerance: CGFloat = 8, inner: CGFloat? = nil
  ) -> Handle? {
    let inner = inner ?? tolerance
    /// 靠近哪一侧：-1 小的那条边、1 大的那条边、0 都不靠近、nil 在带外（两侧都靠近时取近的）
    func side(_ value: CGFloat, _ low: CGFloat, _ high: CGFloat) -> Int? {
      guard value >= low - tolerance, value <= high + tolerance else { return nil }
      let nearLow = value <= low + inner
      let nearHigh = value >= high - inner
      if nearLow, nearHigh { return value - low <= high - value ? -1 : 1 }
      return nearLow ? -1 : nearHigh ? 1 : 0
    }
    guard let x = side(point.x, rect.minX, rect.maxX), let y = side(point.y, rect.minY, rect.maxY)
    else { return nil }
    return Handle(x: x, y: y)
  }

  /// 拖手柄：从按下时的选区 original 出发，把手柄管的边移到 point（先夹进 bounds）；越过对边就翻过去。宽高至少 1 点。
  /// ratio（宽 / 高：⇧ 时是原选区的比例，或锁着的预设）：拖角按拖得更远的那边定大小，拖边时另一边跟着变、以原中心对齐；
  /// fromCenter（⌥）：对边反向一起动，中心不动
  static func resized(
    _ original: CGRect, _ handle: Handle, to point: CGPoint, within bounds: CGRect,
    ratio: CGFloat? = nil, fromCenter: Bool = false
  ) -> CGRect {
    let x = min(max(point.x, bounds.minX), bounds.maxX)
    let y = min(max(point.y, bounds.minY), bounds.maxY)
    let movesX = handle.movesMinX || handle.movesMaxX
    let movesY = handle.movesMinY || handle.movesMaxY
    // 不动的是对边，⌥ 时是中心；锁比例拖边时另一个方向也以中心对齐
    let centerX = fromCenter || (!movesX && ratio != nil)
    let centerY = fromCenter || (!movesY && ratio != nil)
    let fixed = CGPoint(
      x: centerX ? original.midX : handle.movesMinX ? original.maxX : original.minX,
      y: centerY ? original.midY : handle.movesMinY ? original.maxY : original.minY)
    var width = movesX ? abs(x - fixed.x) * (centerX ? 2 : 1) : original.width
    var height = movesY ? abs(y - fixed.y) * (centerY ? 2 : 1) : original.height
    if let ratio {
      if movesX, movesY {
        if width >= height * ratio { height = width / ratio } else { width = height * ratio }
      } else if movesX {
        height = width / ratio
      } else {
        width = height * ratio
      }
    }
    /// 固定点在框里的位置：往哪侧拖就往哪侧长（正好压在对边上时按手柄那一侧）
    func side(_ moves: Bool, _ center: Bool, _ value: CGFloat, _ fixed: CGFloat, _ low: Bool)
      -> CGFloat
    {
      if center { return 0.5 }
      guard moves else { return 0 }
      return value > fixed ? 0 : value < fixed ? 1 : low ? 1 : 0
    }
    return fitted(
      fixed: fixed, size: CGSize(width: width, height: height),
      anchor: CGPoint(
        x: side(movesX, centerX, x, fixed.x, handle.movesMinX),
        y: side(movesY, centerY, y, fixed.y, handle.movesMinY)),
      keepsRatio: ratio != nil, within: bounds)
  }

  /// 拖出新框：从锚点拉到 point。ratio（宽 / 高：⇧ 时 1，或锁着的预设）按拖得更远的那边定大小；fromCenter（⌥）时锚点是中心。
  /// 超出 bounds 就缩小（锁比例时等比缩），锚点不动
  static func drawn(
    from anchor: CGPoint, to point: CGPoint, ratio: CGFloat? = nil, fromCenter: Bool = false,
    within bounds: CGRect
  ) -> CGRect {
    var width = abs(point.x - anchor.x)
    var height = abs(point.y - anchor.y)
    if let ratio {
      width = max(width, height * ratio)
      height = width / ratio
    }
    let scale: CGFloat = fromCenter ? 2 : 1
    return fitted(
      fixed: anchor, size: CGSize(width: width * scale, height: height * scale),
      anchor: CGPoint(
        x: fromCenter ? 0.5 : point.x >= anchor.x ? 0 : 1,
        y: fromCenter ? 0.5 : point.y >= anchor.y ? 0 : 1),
      keepsRatio: ratio != nil, within: bounds)
  }

  /// 固定点 fixed 在框里的相对位置是 anchor（0 左 / 下边、0.5 中心、1 右 / 上边）：超出 bounds 就缩小（keepsRatio 时等比缩），
  /// 宽高至少 1 点，补出来的那点也别越过 bounds（越界的选区裁不出图）
  private static func fitted(
    fixed: CGPoint, size: CGSize, anchor: CGPoint, keepsRatio: Bool, within bounds: CGRect
  ) -> CGRect {
    /// 固定点往两侧各还有多少地方，折成这个方向最多多长
    func room(_ value: CGFloat, _ k: CGFloat, _ low: CGFloat, _ high: CGFloat) -> CGFloat {
      max(
        0, min(k < 1 ? (high - value) / (1 - k) : .infinity, k > 0 ? (value - low) / k : .infinity))
    }
    let maxWidth = room(fixed.x, anchor.x, bounds.minX, bounds.maxX)
    let maxHeight = room(fixed.y, anchor.y, bounds.minY, bounds.maxY)
    var width = size.width
    var height = size.height
    if keepsRatio {
      let shrink = min(
        1, width > maxWidth ? maxWidth / width : 1, height > maxHeight ? maxHeight / height : 1)
      width *= shrink
      height *= shrink
    } else {
      width = min(width, maxWidth)
      height = min(height, maxHeight)
    }
    width = max(width, 1)
    height = max(height, 1)
    return CGRect(
      x: min(max(fixed.x - width * anchor.x, bounds.minX), bounds.maxX - width),
      y: min(max(fixed.y - height * anchor.y, bounds.minY), bounds.maxY - height),
      width: width, height: height)
  }

  /// 吸附：threshold 内离 value 最近的候选边；没有就原值，edge 为 nil（吸上了才画参考线）
  static func snapped(_ value: CGFloat, to edges: [CGFloat], threshold: CGFloat = 6)
    -> (value: CGFloat, edge: CGFloat?)
  {
    guard let nearest = edges.min(by: { abs($0 - value) < abs($1 - value) }),
      abs(nearest - value) <= threshold
    else { return (value, nil) }
    return (nearest, nearest)
  }

  /// ⌘ / ⌥ + 方向键：把 edge 那条边往外推 delta（负数往里收）；短边不小于 minimumSide（本来就更小的不再收），夹在 bounds 里
  static func pushed(_ rect: CGRect, _ edge: Handle, by delta: CGFloat, within bounds: CGRect)
    -> CGRect
  {
    var (minX, minY, maxX, maxY) = (rect.minX, rect.minY, rect.maxX, rect.maxY)
    let minWidth = min(rect.width, minimumSide)
    let minHeight = min(rect.height, minimumSide)
    switch edge {
    case .left: minX = min(max(minX - delta, bounds.minX), maxX - minWidth)
    case .right: maxX = max(min(maxX + delta, bounds.maxX), minX + minWidth)
    case .bottom: minY = min(max(minY - delta, bounds.minY), maxY - minHeight)
    case .top: maxY = max(min(maxY + delta, bounds.maxY), minY + minHeight)
    default: return rect
    }
    return CGRect(x: minX, y: minY, width: maxX - minX, height: maxY - minY)
  }

  /// 点过的那条边 / 那个角跟着方向键走（纯函数，issue #126）：角横竖两条边都动，边只认和它垂直的方向，
  /// 短边、屏幕边的限制同 pushed。delta 是方向键的位移（点，AppKit 坐标 y 朝上）
  static func nudged(_ rect: CGRect, _ handle: Handle, by delta: CGSize, within bounds: CGRect)
    -> CGRect
  {
    var rect = rect
    if handle.movesMinX { rect = pushed(rect, .left, by: -delta.width, within: bounds) }
    if handle.movesMaxX { rect = pushed(rect, .right, by: delta.width, within: bounds) }
    if handle.movesMinY { rect = pushed(rect, .bottom, by: -delta.height, within: bounds) }
    if handle.movesMaxY { rect = pushed(rect, .top, by: delta.height, within: bounds) }
    return rect
  }

  /// 尺寸胶囊输入的像素宽高 → 选区：左上角 (minX, maxY) 不动（先对齐到像素格，和 pixelRect 往外取整的一样：左边向下、
  /// 上边向上，不然小数点的选区一输入左上角就挪一像素），按每点几像素 scale 换成点，往右下长、夹进 bounds（至少 1 点）
  static func sized(_ rect: CGRect, pixels: CGSize, scale: CGSize, within bounds: CGRect) -> CGRect
  {
    let left = (rect.minX * scale.width).rounded(.down) / scale.width
    let top = (rect.maxY * scale.height).rounded(.up) / scale.height
    let width = min(max(pixels.width / scale.width, 1), bounds.maxX - left)
    let height = min(max(pixels.height / scale.height, 1), top - bounds.minY)
    return CGRect(x: left, y: top - height, width: width, height: height)
  }

  /// 比例预设（尺寸胶囊的菜单）：宽 / 高，nil = 自由
  static let ratios: [(title: String, value: CGFloat?)] = [
    (String(localized: "自由", comment: "截图比例：不锁定"), nil), ("1:1", 1), ("4:3", 4.0 / 3), ("3:2", 1.5),
    ("16:9", 16.0 / 9), ("9:16", 9.0 / 16),
  ]

  static func ratioTitle(_ ratio: CGFloat?) -> String {
    ratios.first { $0.value == ratio }?.title ?? String(localized: "自由", comment: "截图比例：不锁定")
  }

  /// 套用比例预设：宽不变、高按比例，顶边和水平中心不动；下面放不下就按剩下的高反推宽（只会变窄，不会出屏）
  static func applying(_ ratio: CGFloat, to rect: CGRect, within bounds: CGRect) -> CGRect {
    var width = rect.width
    var height = width / ratio
    if rect.maxY - height < bounds.minY {
      height = rect.maxY - bounds.minY
      width = height * ratio
    }
    return CGRect(x: rect.midX - width / 2, y: rect.maxY - height, width: width, height: height)
  }

  /// 平移选区，整块留在 bounds 里（大小不变）
  static func moved(_ rect: CGRect, by delta: CGSize, within bounds: CGRect) -> CGRect {
    var moved = rect.offsetBy(dx: delta.width, dy: delta.height)
    moved.origin.x = min(max(moved.minX, bounds.minX), bounds.maxX - rect.width)
    moved.origin.y = min(max(moved.minY, bounds.minY), bounds.maxY - rect.height)
    return moved
  }

  /// 实时画面上截 / 录一块选区（长截图、录屏共用）：选区（点，AppKit 全局坐标）夹进这块屏（frame，全局）、四边对齐到整点
  /// （scale = 每点几像素），返回对齐后的选区（全局）和 ScreenCaptureKit 的 sourceRect（屏内、点、原点左上）。
  /// 2x 屏上选区能停在半点（奇数像素）上，但 sourceRect 有一边不在整点上，系统就把整块画面重新缩放一遍：字边发虚，长截图
  /// 每一行都和上一帧差一点、一直「对不上」（2026-12-30 本机 27.3 实测，三成像素变样）。往外扩到整点，最多多出 1 个像素
  static func captureRect(_ region: CGRect, in screen: CGRect, scale: CGFloat) -> (
    region: CGRect, source: CGRect
  ) {
    let local = region.intersection(screen).offsetBy(dx: -screen.minX, dy: -screen.minY)
    // 先去掉零头，免得 500.0001 也多扩一点
    let pixel = { (value: CGFloat) in (value * scale).rounded() / scale }
    let snapped = CGRect(
      x: pixel(local.minX), y: pixel(local.minY), width: pixel(local.width),
      height: pixel(local.height)
    ).integral.intersection(CGRect(origin: .zero, size: screen.size))  // 往外取整别出屏
    return (
      snapped.offsetBy(dx: screen.minX, dy: screen.minY),
      CGRect(
        x: snapped.minX, y: screen.height - snapped.maxY, width: snapped.width,
        height: snapped.height)
    )
  }

  /// 上次的区域（全局坐标）放到哪块屏上：相交面积最大的那块，夹进该屏，返回屏的下标和屏内坐标。
  /// 屏幕变了（外接屏拔掉）、完全落在屏外时返回 nil
  static func placement(of region: CGRect, in screens: [CGRect]) -> (index: Int, rect: CGRect)? {
    let areas = screens.map { screen -> CGFloat in
      let overlap = screen.intersection(region)
      return overlap.isNull ? 0 : overlap.width * overlap.height
    }
    guard let best = areas.indices.max(by: { areas[$0] < areas[$1] }), areas[best] > 0 else {
      return nil
    }
    let screen = screens[best]
    let rect = screen.intersection(region).offsetBy(dx: -screen.minX, dy: -screen.minY)
    return (best, rect)
  }
}

/// 一次框选会话：管各屏遮罩、选区只留一块屏、D 键上次区域、锁着的比例、结束时收起遮罩并交回结果
final class SelectionSession {
  /// 截图调整时按 R 切成录屏（SelectionView.switchToRecording），其余一直不变
  var mode: SelectionView.Mode
  /// 松手即确认时屏幕上方的提示，几段之间用「 · 」隔开（截图、录屏、⌥S 模式自己拼）
  let hint: String
  /// 上次截图的区域（全局坐标）
  let lastRegion: CGRect?
  /// 一开始就选中上次的区域
  var preselectsLastRegion = false
  /// 录屏框选时录制条上开着摄像头：圆形小窗跟着选区（AppDelegate 给，截图、录屏的框选都给——截图里按 R 也能切成录屏；
  /// 单测、截图自检是 nil）。交回 .record 时留给录屏接着用，别的结果（取消、出图）收掉——只收这次框选自己摆出来的
  var camera: RecordCamera?
  /// 这次框选摆出过摄像头小窗（录屏中截图的框选不碰录屏那边的小窗）
  private var showsCamera = false
  /// 截图里按 R / 点「录屏」那一刻问现在能不能录屏（AppDelegate 给：正在录音、已经在录屏、正在装更新时返回岛的两段）：
  /// 不能就停在截图里提示，不切（C9-a，不等框完按 ● 才拒、丢掉选区）
  var recordingBlocker: () -> (title: String, detail: String)? = { nil }
  /// 工具栏「翻译」的就地翻译（AppDelegate 给，截图框选总给）：给选区的图，交回覆盖了译文的图；失败时带一句原因。
  /// 用不用看点的那一刻的设置（SelectionView.translatesInPlace）；nil = 没有翻译能力，点翻译时退回「收起遮罩、走翻译浮窗」
  var translate: ScreenshotOverlay.Translate?
  /// 就地翻译能挑的服务（启用的，按试的顺序；AppDelegate 给）
  var translateServices: () -> [TranslateService] = { [] }
  /// 就地翻译译成什么语言（nil = 自动）：先跟着翻译浮窗顶上固定的，在截图页里换了只管这一次截图
  var translateTarget = Lang.fixedTarget
  /// 框完松手、单击选中就直接翻（⌥S：截图翻译 = 截图 + 自动点「翻译」）
  var autoTranslates = false
  /// 框完松手、单击选中就直接转长截图（「长截图」的快捷键；选区太矮的照样提示，留在调整里拉高了再按 S）
  var autoScrolls = false
  /// 画过标注时退出要按两下（第五轮体检 E8，SelectionView.cancel）：上膛记在会话上，几块屏共用——在一块屏上按 Esc、
  /// 到另一块屏点 ✕ 也是两下
  var discardArm = RecordingHUD.Discard()
  /// 尺寸胶囊里锁着的比例（宽 / 高，RegionSelector.ratios 里的一个）：之后框选、拖边都按它，选「自由」解锁。整个会话共用
  var lockedRatio: CGFloat?
  /// 悬停时认窗口里的元素（截图、录屏开始时按 elementsAllowed 定；单测、截图自检直接设）
  var findsElements = false
  /// Tab 切成了只认窗口（只管这一次框选，几块屏共用）
  var windowOnly = false
  /// 问元素的那个函数（单测、截图自检换成假的，不碰真的 App）；默认的带着这次框选的缓存
  lazy var findElements: (pid_t, CGPoint) -> ElementFinder.Answer = { [hits] pid, point in
    ElementFinder.query(pid: pid, at: point, cache: hits)
  }
  /// 单击窗口出图时单独截那扇窗口（N1，WindowShot.snapshot）；单测、截图自检换成假的——真的会去问 ScreenCaptureKit
  var snapshotWindow: (CGWindowID) async -> CGImage? = { await WindowShot.snapshot($0) }
  /// 量窗口的圆角（WindowShot.cornerRadius）；单测、截图自检换成假的
  var measureRadius: (CGWindowID) async -> CGFloat? = { await WindowShot.cornerRadius(of: $0) }
  /// 这次框选量过的窗口圆角（点），和正在量的那一扇（一次只量一扇）
  private var radii: [CGWindowID: CGFloat] = [:]
  private var measuring: CGWindowID?

  /// 那扇窗口的圆角（点）：量过的直接给；没量过的先给 WindowShot.defaultRadius、开始量（前一扇还没量完就等下一次问），
  /// 量完各屏重画一次（还悬停 / 选着它的就换成量出来的；量不出的按默认的记下，不再量）
  func windowRadius(_ id: CGWindowID) -> CGFloat {
    if let known = radii[id] { return known }
    if measuring == nil {
      measuring = id
      let measure = measureRadius
      Task { [weak self] in
        let radius = await measure(id)
        guard let self else { return }
        measuring = nil
        radii[id] = radius ?? WindowShot.defaultRadius
        for view in views { view.refresh() }
      }
    }
    return WindowShot.defaultRadius
  }
  /// 这次框选问元素的缓存（单测直接设 woken）
  let hits = ElementFinder.Cache()
  /// 问过超时的 App：这次框选不再问它，只认窗口（卡住的 App 每动一下鼠标都等一次就卡成幻灯片了）
  var silentApps: Set<pid_t> = []
  /// 也认网页里的元素（设置 › 截图的子开关；截图、录屏开始时定）：第一次问一个 App 前读一次它的角色，浏览器内核的 App
  /// 才打开辅助功能（ElementFinder.Cache.wakes）
  var wakesWebContent = false {
    didSet { hits.wakes = wakesWebContent }
  }

  /// 刚叫醒过 pid：离下一个该再问的时刻（ElementFinder.settles）还差多久（指针停着不动时，SelectionView 到点再问一次）；
  /// 不是刚叫醒的 nil
  func recheckDelay(for pid: pid_t) -> Duration? {
    hits.woken[pid].flatMap { ElementFinder.recheckDelay(wokenAt: $0, now: .now) }
  }

  /// pid 刚叫醒不久（ElementFinder.wakeGrace）：问超时了也不记成卡住
  func spares(_ pid: pid_t) -> Bool {
    hits.woken[pid].map { $0.duration(to: .now) < ElementFinder.wakeGrace } ?? false
  }

  /// 丢掉 pid 那个 App 上次问的结果（叫醒后它的界面元素换了一批）
  func forget(_ pid: pid_t) {
    hits.entries[pid] = nil
  }

  /// 设置 › 截图开着、且有辅助功能授权（没授权照旧只认窗口，不弹框、不催：拍板 D2；只给了几个 App 的，在那几个里照认）
  static var elementsAllowed: Bool {
    UserDefaults.standard.bool(forKey: Prefs.screenshotFindsElements)
      && (Permissions.isAccessibilityTrusted || Permissions.isLimitedToChosenApps)
  }

  /// 设置 › 截图「也认网页里的元素」开着（总开关和授权看 elementsAllowed）
  static var webElementsAllowed: Bool {
    UserDefaults.standard.bool(forKey: Prefs.screenshotFindsWebElements)
  }
  private var overlays: [SelectionOverlay] = []
  /// 只冻结了一块屏（设置 › 截图「只冻结鼠标所在的屏幕」）时，看没盖遮罩的屏上的点击（别的 App 收到的才进全局监听）
  private var outsideClicks: Any?
  /// 各屏的画面（start 时填上；单测直接放几个屏外窗口里的视图进来，不弹遮罩）
  var views: [SelectionView] = []
  /// 交回结果（单测直接接上它，不走 start 弹遮罩）
  var continuation: CheckedContinuation<RegionSelector.Outcome?, Never>?

  init(mode: SelectionView.Mode, hint: String = "", lastRegion: CGRect? = nil) {
    self.mode = mode
    self.hint = hint
    self.lastRegion = lastRegion
  }

  func start(
    _ shots: [ScreenCapture.Shot],
    continuation: CheckedContinuation<RegionSelector.Outcome?, Never>
  ) {
    self.continuation = continuation
    overlays = shots.map { SelectionOverlay(shot: $0, session: self) }
    views = overlays.map(\.selectionView)
    for view in views { view.translateHandler = translate }
    guard !overlays.isEmpty else { return finish(nil) }
    let level = ScreenCapture.coverLevel()
    for overlay in overlays {
      overlay.level = level
      overlay.orderFrontRegardless()
    }
    // 鼠标不动时收不到 mouseMoved：先设一次十字光标
    NSCursor.crosshair.set()
    // 鼠标所在屏的遮罩接收按键；其它屏的遮罩靠 acceptsFirstMouse 直接响应拖动。
    // 含上边（NSScreen.index）：光标在屏幕最上一行时 y 正好等于 frame.maxY
    let mouse = NSEvent.mouseLocation
    let key =
      NSScreen.index(containing: mouse, in: overlays.map(\.frame)).map { overlays[$0] }
      ?? overlays[0]
    key.makeKey()
    Log.screenshot.info(
      "开始框选：\(mode) · \(overlays.count) 块屏 · 鼠标在屏 \(overlays.firstIndex(of: key) ?? 0)\(preselectsLastRegion ? " · 选上次区域" : "")"
    )
    // 放大镜一出来就在光标处
    let view = key.selectionView
    view.mouse = view.clamped(view.convert(key.convertPoint(fromScreen: mouse), from: nil))
    if preselectsLastRegion { selectLastRegion() }
    // 有屏没冻住：还没框选时点到那块屏就收起这次框选（那一下照常落到底下的 App 上）；选了、画了的不收，点回遮罩接着来
    if overlays.count < NSScreen.screens.count {
      outsideClicks = NSEvent.addGlobalMonitorForEvents(
        matching: [.leftMouseDown, .rightMouseDown, .otherMouseDown]
      ) { [weak self] _ in
        MainActor.assumeIsolated {
          guard let self, !self.hasSelection(besides: nil) else { return }
          self.finish(nil)
        }
      }
    }
  }

  /// 日志里框选交回了什么（英文标识：在 Log 调用外面拼的词不进多语言目录）
  static func outcomeLabel(_ outcome: RegionSelector.Outcome?) -> String {
    switch outcome {
    case nil: "cancel"
    case .capture(let capture):
      "\(capture.action) \(capture.image.width)×\(capture.image.height) px\(capture.window != nil ? " window" : "")"
    case .color: "color"
    case .scroll: "scroll"
    case .record: "record"
    case .text: "text"
    }
  }

  /// 除 view 以外有没有屏上有选区（view 为 nil 时看全部屏）
  func hasSelection(besides view: SelectionView?) -> Bool {
    views.contains { $0 !== view && $0.selection != nil }
  }

  /// 除 view 以外有没有屏上画了标注（含正在输入、还没收下的文字）：会清掉那块屏的操作（右键、换屏框选、D）不做
  func hasAnnotations(besides view: SelectionView) -> Bool {
    views.contains { $0 !== view && $0.hasAnnotations }
  }

  /// 这块屏开始操作：别的屏清掉选区、悬停和放大镜（选区只在一块屏上）
  func activate(_ view: SelectionView) {
    for other in views where other !== view { other.reset() }
  }

  /// D 键 / ⌥X：选中上次的区域（落在哪块屏就在哪块屏上）；没有或已不在任何屏上时提示音。
  /// 返回 false = 上次的区域在别的屏上、跳过去会清掉这边画的标注，没跳（调用方提示，同右键）
  @discardableResult
  func selectLastRegion() -> Bool {
    guard let lastRegion,
      let (index, rect) = RegionSelector.placement(
        of: lastRegion, in: views.map { $0.window?.frame ?? .zero })
    else {
      NSSound.beep()
      return true
    }
    let view = views[index]
    guard !hasAnnotations(besides: view) else { return false }
    activate(view)
    view.window?.makeKey()
    view.select(rect)
    return true
  }

  /// 摄像头小窗摆到选区（全局坐标）的右下角、跟着它走，压着 avoid（录制条）就抬上去；小窗的 ✕ 关掉时各屏的录制条开关跟上
  /// （录制条上自己点的已经换过图，onDismiss 只在点 ✕ 时来）
  func showCamera(region: CGRect, visible: CGRect, avoid: [CGRect] = []) {
    guard let camera else { return }
    if !showsCamera {
      showsCamera = true
      camera.onDismiss = { [weak self] in
        for view in self?.views ?? [] { view.recordBar?.refreshCamera() }
      }
    }
    camera.follow(region: region, visible: visible, avoid: avoid)
  }

  /// 没有选区了（右键重新框）：先藏起来、摄像头不停；关了摄像头（closing）就收掉
  func hideCamera(closing: Bool) {
    guard showsCamera, let camera else { return }
    guard closing else { return camera.hide() }
    showsCamera = false
    camera.close()
  }

  /// 结果立刻交回、遮罩立刻收起，键盘马上回到原 App（淡出期间还当着 key 的话，接着打的字全被吞掉）。
  /// 取消时由系统淡出（临时 .utilityWindow 再 orderOut；减弱动态效果时直接消失。浮层 OverlayPanel 原来也这么淡，
  /// 毛玻璃底会泛白、2026-10-03 改成替身淡出；遮罩的底是不透明的冻结帧，没人报过这个问题，没实测），
  /// 出图时没有退场动画（S1 飞行卡片接手）
  func finish(_ outcome: RegionSelector.Outcome?) {
    guard let continuation else { return }
    self.continuation = nil
    Log.screenshot.info("框选结束：\(Self.outcomeLabel(outcome))")
    if let outsideClicks { NSEvent.removeMonitor(outsideClicks) }
    outsideClicks = nil
    // 会话收了：还在跑的翻译停掉，剩下的段不该继续往服务发请求（Esc 那条由 cancelTranslation 自己再兜一次）
    for view in views {
      view.cancelTranslation()
      view.stopPickingText()
    }
    let closing = overlays
    overlays = []
    views = []
    NSCursor.arrow.set()
    for overlay in closing {
      overlay.animationBehavior = outcome == nil && !Style.reduceMotion ? .utilityWindow : .none
      overlay.orderOut(nil)
      overlay.animationBehavior = .none
    }
    continuation.resume(returning: outcome)
    // 摄像头小窗：开录的留给录屏接着用（ScreenRecorder 接手），别的结果收掉；没摆过的不碰。放在遮罩收起、结果交回之后：
    // 停摄像头在主线程等设备关好，先停的话这段时间遮罩还拿着键盘，按了 Esc 接着打的字会被吞
    if case .record = outcome {
      if showsCamera { camera?.onDismiss = {} }
    } else {
      hideCamera(closing: true)
    }
  }
}

/// 一块屏幕的遮罩。无边框窗口默认当不了 key（收不到 Esc），所以要子类化
final class SelectionOverlay: NSPanel {
  let selectionView: SelectionView

  init(shot: ScreenCapture.Shot, session: SelectionSession) {
    selectionView = SelectionView(
      image: shot.image, windows: shot.windows, owners: shot.owners, windowIDs: shot.windowIDs,
      session: session)
    // styleMask 必须在 init 里一次写全：.nonactivatingPanel 初始化后再加不生效
    super.init(
      contentRect: shot.screen.frame, styleMask: [.borderless, .nonactivatingPanel],
      backing: .buffered, defer: false)
    // 盖住菜单栏、程序坞和其它 App 开着的弹出菜单；屏上有层级更高的小窗时 SelectionSession.start 再往上抬（coverLevel）
    level = NSWindow.Level(rawValue: NSWindow.Level.popUpMenu.rawValue + 1)
    collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary, .ignoresCycle]
    hidesOnDeactivate = false
    isReleasedWhenClosed = false
    hasShadow = false
    animationBehavior = .none
    // 完全不透明的窗口盖满屏幕，系统会把底下的窗口都报成看不见（occlusionState，2026-12-30 实测；差千分之一就不算盖住），
    // 浏览器内核对看不见的网页会停下来，读不到里面的元素。眼睛看不出差别；要认网页里的元素时才这样，平时底下的窗口照旧歇着
    if session.wakesWebContent { alphaValue = 0.999 }
    acceptsMouseMovedEvents = true
    // 本 App 从不激活：不设的话工具栏按钮的提示（快捷键、保存位置）永远不出来
    allowsToolTipsWhenApplicationIsInactive = true
    contentView = selectionView
    initialFirstResponder = selectionView
    setFrame(shot.screen.frame, display: false)
  }

  override var canBecomeKey: Bool { true }

  /// 无边框窗口也别被挪到菜单栏下面
  override func constrainFrameRect(_ frameRect: NSRect, to screen: NSScreen?) -> NSRect {
    frameRect
  }
}
