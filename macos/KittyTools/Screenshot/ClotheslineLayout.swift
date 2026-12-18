// 晾衣绳的几何与时机（第十族，2026-10-26 拍板，macos/build/research/clothesline-2026-10-26/decisions.html；
// 纯函数，配单测 ClotheslineTests）：屏幕顶上一根绳子，截图挂在上面。
// 绳子两端固定在屏幕两边、中间自然下垂（一条静止的二次贝塞尔；动起来的那点起伏在 ClotheslineMotion），**正中间断开一段**给刘海岛让位（拍板 C2）；
// 卡片一张张从两边往中间挂（第 1 张最左、第 2 张最右、第 3 张挨着第 1 张……），谁都不占中间那一段，
// 所以岛冒出来也不用挪照片。最多 8 张，屏幕窄时按宽度减（B3）。
// 什么时候滑下来 / 收起（C1，和程序坞预览一个脾气；2026-12-14 拍板 D1 D2 收窄，12-17 改成左右半边）：指针在菜单栏
// 刘海左边那一整段（可设成右边、整条、不用悬停）上停住才算要看它（岛占着的那一块不算——那是刘海岛的；停多久可设），离开面板和那一条满 0.4 秒才收；按鼠标位置算，不用追踪区的进出（面板改尺寸会重建追踪区、
// 淡出时进来的事件会丢，mac-dock-preview §5）。
// nonisolated：绳子的形状在 SwiftUI 的渲染线程上问 path(in:)（mac-native §3），这些几何都不绑主线程。

import AppKit

nonisolated enum ClotheslineLayout {
  /// 卡片的高（宽按原图的比例算，夹在 cardWidths 里）：常驻缩略图的一半出头，一排挂得下 8 张
  static let cardHeight: CGFloat = 92
  static let cardWidths: ClosedRange<CGFloat> = 64...180
  /// 卡片之间、离屏幕两边（两头的卡片跟着绳子斜得最厉害，留宽一点别让角出屏幕）
  static let spacing: CGFloat = 10
  static let sideInset: CGFloat = 44
  /// 两端钉在哪（面板内坐标）：**在面板上沿以上**，所以两头和中间断口那四个端点都藏在菜单栏后面、
  /// 看不见（2026-10-26 用户：「绳子两边的点…期望往上一点，隐藏起来」）。绳子沉得快，离端点十几点就落进
  /// 面板里了，看着就是从菜单栏底下伸出来的一条
  static let ropeTop: CGFloat = -6
  /// 绳子动起来时最多再往下走多少（卡片落上来砸下去 10、滑下来到位一沉 10，ClotheslineMotion）：面板按这个多留地方
  static let motionRoom: CGFloat = 24
  /// 挂点到卡片顶边：绳子从夹子中间穿过去（样机里卡片画在 node.y + 6）。夹子按这个距离咬住卡片（夹子的图钉在卡片上）；
  /// 每张卡实际挂多远另加 hangSpread（hang(for:)）
  static let hangDrop: CGFloat = 6
  /// 每张卡在绳子上卡得高低不一（2026-12-09 用户：「夹子和绳子的位置」随机一下，选的是「夹子上下错开，卡片跟着高低不一」）：
  /// 绳子穿过夹子的高度按编号在这个范围里散开，夹子咬卡片的深浅不变，所以卡片跟着一高一低。负的 = 挂得更高。
  /// 夹子的图从绳子那一点算是 y −18…12：绳子落在 −9…3，一直在夹腿上
  static let hangSpread: ClosedRange<CGFloat> = -3...9
  /// 绳子粗细、墨色的透明度、底下那道影（线宽 +1、往下偏 2.5、black 0.16）、上沿一道细高光（白 0.35、0.5 pt、
  /// 往上偏 0.4：看着是一根圆的线，2026-12-09 第 2 批）。
  /// 两端不画挂点：端点本来就在面板外面，画了也看不见（上面 ropeTop 那条）
  static let ropeWidth: CGFloat = 1.5
  static let ropeInk: Double = 0.55
  static let ropeShadowOffset: CGFloat = 2.5
  static let ropeShadowInk: Double = 0.16
  static let ropeHighlight: Double = 0.35
  static let ropeHighlightWidth: CGFloat = 0.5
  static let ropeHighlightOffset: CGFloat = -0.4
  /// 鼠标停在卡片上：以顶边为轴放大这么多（像被拿起来一点，拍板 D3）
  static let hoverLift: CGFloat = 1.03
  /// 固定住的那几张的夹子：深灰（一眼看得出哪几张不会被挤掉，2026-12-09 第 3 批）
  static var keptPeg: NSColor { NSColor(srgbRed: 0.33, green: 0.34, blue: 0.37, alpha: 1) }
  /// 空格看大图：最大占可见区多少、最小多大（点）
  static let previewShare: CGFloat = 0.8
  static let previewMinimum = CGSize(width: 360, height: 240)

  /// 拖出去的那份许怎么放（第 3 批）：拖出目录里那份（现合成的成品、录制的克隆）许拷贝、**移动**（拖进文件夹——
  /// 访达在同一块盘上放下来就是移动，卡片跟着取下）和删除（拖到废纸篓就取下）；拖的是用户自己的文件（克隆不了）只许拷贝。
  /// ponytail: 拖进另一块盘上的文件夹访达给的是拷贝，和拖进别的 App 分不出来，那时卡片留着
  static func dragOperations(for file: URL) -> NSDragOperation {
    ShotHistory.isDisposable(file) ? [.copy, .move, .delete] : .copy
  }

  /// 空格看大图的框（屏幕坐标）：按原图的点尺寸，放不下等比缩到可见区的 previewShare，最小 previewMinimum，摆在可见区正中
  static func previewFrame(pixels: CGSize, scale: CGFloat, visible: CGRect) -> CGRect {
    let natural = CGSize(
      width: max(pixels.width, 1) / max(scale, 1), height: max(pixels.height, 1) / max(scale, 1))
    let fit = min(
      1, visible.width * previewShare / natural.width,
      visible.height * previewShare / natural.height)
    let size = CGSize(
      width: max(natural.width * fit, previewMinimum.width),
      height: max(natural.height * fit, previewMinimum.height))
    return CGRect(
      x: visible.midX - size.width / 2, y: visible.midY - size.height / 2, width: size.width,
      height: size.height)
  }
  /// 中间给刘海岛让出来的那一段至少这么宽（C2）：刘海屏按刘海宽 + 两边各 12
  static let minimumGap: CGFloat = 220
  /// 最多挂几张（B3）
  static let maxCards = 8
  /// 卡片四周给阴影留的余量（面板比卡片高这么多）
  static let shadowMargin: CGFloat = 18
  /// 悬停时右上角那个 ✕（和常驻缩略图的圆钮同样大）和它离卡片边的距离；✕ 左边隔 buttonGap 是「固定」那个圆钮
  /// （2026-12-11 用户要的，同样大）
  static let closeSide: CGFloat = 22
  static let closeInset: CGFloat = 6
  static let buttonGap: CGFloat = 4
  /// 取下的卡片往下坠多少、淡出多久
  static let leaveDrop: CGFloat = 60
  static let leaveDuration: Double = 0.22
  /// 每张卡静止时自带的一点小歪（按编号算：同一张每次都一样，截图自检才稳）：±1°，再加上夹子偏带出来的垂（lean）。
  /// 一个夹子夹着的照片是往下垂的，**不跟绳子的坡度歪**（2026-12-09 重做：原来跟坡度 × 0.6，两头那几张一直歪 9°）
  static let tiltRange: Double = 0.035
  /// 夹子夹在上沿的哪儿（相对卡片宽度、从正中算）：按编号在 ±clipRange 里散开（2026-12-09 用户：「夹子都是居中的，随机一下」）
  static let clipRange: Double = 0.22
  /// 夹子偏到一边，另一头往下垂多少（弧度 / 偏的比例）：偏满 0.22 垂约 2°。**不按真的重心算**——真挂着的话重心要落到
  /// 夹子正下面，偏两成要歪二十来度，一排看着乱
  static let lean: Double = 0.16
  /// 静止时最多歪多少（单测扫它）
  static let maxTilt = tiltRange / 2 + clipRange * lean

  /// 编号打散成一个数（FNV-1a）：小歪、夹子的左右、夹子的上下各取一段，互不相关
  static func scatter(_ id: UUID) -> UInt64 {
    var hash: UInt64 = 0x9E37_79B9_7F4A_7C15
    for byte in withUnsafeBytes(of: id.uuid, Array.init) {
      hash = (hash ^ UInt64(byte)) &* 0x0100_0000_01B3
    }
    return hash
  }

  /// 这张卡的夹子在哪（相对宽度，-clipRange…clipRange；0 = 正中）
  static func clip(for id: UUID) -> Double {
    (Double(scatter(id) / 1000 % 1000) / 1000 - 0.5) * 2 * clipRange
  }

  /// 这张卡挂在绳子下面多远（卡片上沿到夹子那一点的绳子）：hangDrop + 按编号在 hangSpread 里取一个
  static func hang(for id: UUID) -> CGFloat {
    let unit = CGFloat(scatter(id) / 1_000_000 % 1000) / 1000
    return hangDrop + hangSpread.lowerBound + unit * (hangSpread.upperBound - hangSpread.lowerBound)
  }

  /// 这张卡静止时歪多少（弧度，顺时针为正）：自己那点小歪 + 夹子偏右时左边往下垂（逆时针）、偏左时右边往下垂
  static func tilt(for id: UUID) -> Double {
    (Double(scatter(id) % 1000) / 1000 - 0.5) * tiltRange - clip(for: id) * lean
  }

  /// 绳子中间垂多少：跨度 400 / 646 / 900 / 1292 垂 50.4 / 66.3 / 86.5 / 116.5 点（跨度很小时按比例封顶）。
  /// 这条线是 2026-10-26「弧度小一点」之后从原来那套质点绳子上量出来的；2026-12-09 重做后绳子就是这条静止的弧线，
  /// 数照旧，弧度和原来一样
  static func restSag(span: CGFloat) -> CGFloat {
    guard span > 0 else { return 0 }
    return min(span * 0.074 + 21, span * 0.25)
  }

  /// 面板多高：绳子 + 垂下去 + 动起来再往下走的余量 + 挂点到卡片顶边 + 卡片 + 阴影余量。
  /// 按中间只让 minimumGap 算（刘海屏让得更宽、跨度更小、垂得更浅，宽一点的估值兜得住）
  static func panelHeight(width: CGFloat) -> CGFloat {
    let span = max((width - minimumGap) / 2, 1)
    return ropeTop + restSag(span: span) + motionRoom + hangDrop + hangSpread.upperBound
      + cardHeight + shadowMargin
  }

  /// 中间断开多宽：刘海那一块两边各多 12，至少 minimumGap
  static func gap(notch: CGRect?) -> CGFloat { max(minimumGap, (notch?.width ?? 0) + 24) }

  /// 绳子的一段：两端 + 控制点（控制点在中点正下方 2 × sag，曲线最低点正好垂 sag）
  struct Rope: Equatable {
    var from: CGPoint
    var to: CGPoint
    var control: CGPoint
  }

  /// 排好的样子：卡片静止时的框和绳子那两段（面板内坐标，原点左上，同 SwiftUI）。
  /// 动起来时卡片的位置和角度由 ClotheslineMotion 的弹簧给（绕着这里的静止位置动），这里管：挂在哪个 x、多宽、
  /// 飞行卡片的落点、减弱动态效果时画成什么样
  struct Plan: Equatable {
    var cards: [CGRect] = []
    /// 每张卡是 sizes 里的第几张：放不下的跳过了，后面小一点的还能挂上，所以不能按先后硬配（B9：原来按顺序 zip，
    /// 换到窄屏上卡片配错了图）
    var indices: [Int] = []
    /// 每张卡挂在哪一边（0 左、1 右），和 cards 一一对应：调用方记下来，下次排时照它（取下一张别的不换边）
    var sides: [Int] = []
    var ropes: [Rope] = []
  }

  /// 绳子在 x 处垂下来多少：两端固定、控制点在中点，所以 x 和参数 t 是线性的，y = 4 × 垂度 × t(1 − t)
  static func drop(x: CGFloat, from: CGFloat, to: CGFloat) -> CGFloat {
    guard to > from else { return 0 }
    let t = min(max((x - from) / (to - from), 0), 1)
    return 4 * restSag(span: to - from) * t * (1 - t)
  }

  /// 一张卡片多宽：按原图的比例，夹在 cardWidths 里（长截图这种细长的不会把绳子占满）
  static func width(of pixels: CGSize) -> CGFloat {
    guard pixels.width > 0, pixels.height > 0 else { return cardHeight }
    let ideal = cardHeight * pixels.width / pixels.height
    return min(max(ideal.rounded(), cardWidths.lowerBound), cardWidths.upperBound)
  }

  /// 排法（B3 C2）：sizes 是挂着的那几张原图的像素尺寸，挂上的先后排在前面。
  /// 第 1 张挂最左、第 2 张挂最右、第 3 张挨着第 1 张……中间那一段留给刘海岛；选中的那一边放不下了就挂另一边，
  /// 两边都放不下的不挂（屏幕窄时挂得少，调用方据此知道该把最旧的取下来）。
  /// sides：已经定了挂哪一边的照它（2026-12-09 评审：原来按第几张单双定左右，取下一张后面的全换边、横穿整块屏）；
  /// 没定的（新挂上的）挂到这时候张数少的那一边，一样多挂左边——都没取下过时就是上面那个一左一右的顺序
  /// clips：每张的夹子在哪（`clip(for:)`；没给是正中）；hangs：每张挂在绳子下面多远（`hang(for:)`；没给是 hangDrop）。
  /// 卡片挂在夹子那一点的绳子下面，所以静止的高度按夹子那一点算
  static func plan(
    _ sizes: [CGSize], width: CGFloat, gap: CGFloat, sides: [Int?] = [], clips: [Double] = [],
    hangs: [CGFloat] = []
  ) -> Plan {
    var plan = Plan()
    let half = ((width - gap) / 2).rounded()
    guard half > sideInset else { return plan }
    plan.ropes = [
      rope(from: 0, to: half),
      rope(from: width - half, to: width),
    ]
    // 两边各一个游标：左边从左往右，右边从右往左
    var cursors = [sideInset, width - sideInset]
    let limits = [half, width - half]
    var counts = [0, 0]
    for (index, size) in sizes.prefix(maxCards).enumerated() {
      let box = Self.width(of: size)
      // 先试该它的那一边，放不下再试另一边
      let wanted = (index < sides.count ? sides[index] : nil) ?? (counts[0] <= counts[1] ? 0 : 1)
      let order = wanted == 0 ? [0, 1] : [1, 0]
      guard
        let side = order.first(where: { side in
          side == 0 ? cursors[0] + box <= limits[0] : cursors[1] - box >= limits[1]
        })
      else { continue }
      let minX = side == 0 ? cursors[side] : cursors[side] - box
      cursors[side] += side == 0 ? box + spacing : -(box + spacing)
      let clip = index < clips.count ? CGFloat(clips[index]) : 0
      let sagging = Self.drop(
        x: minX + box / 2 + clip * box, from: plan.ropes[side].from.x, to: plan.ropes[side].to.x)
      plan.cards.append(
        CGRect(
          x: minX, y: ropeTop + sagging + (index < hangs.count ? hangs[index] : hangDrop),
          width: box, height: cardHeight))
      plan.indices.append(index)
      plan.sides.append(side)
      counts[side] += 1
    }
    return plan
  }

  private static func rope(from: CGFloat, to: CGFloat) -> Rope {
    Rope(
      from: CGPoint(x: from, y: ropeTop), to: CGPoint(x: to, y: ropeTop),
      control: CGPoint(x: (from + to) / 2, y: ropeTop + 2 * restSag(span: to - from)))
  }

  /// 一块屏上这几张能挂下几张（挂不下的调用方把最旧的取下来，B3）
  static func fits(_ sizes: [CGSize], width: CGFloat, gap: CGFloat, sides: [Int?] = []) -> Int {
    plan(sizes, width: width, gap: gap, sides: sides).cards.count
  }

  // MARK: 什么时候滑下来

  /// 面板的上沿：菜单栏下面。**菜单栏自动隐藏时 visible 顶到屏幕顶边**，这时按菜单栏的高往下让——
  /// 面板在状态栏层级（比菜单栏高），贴着屏幕顶边摆的话，鼠标顶上去菜单栏露出来就被它盖住了
  static func top(screen: CGRect, visible: CGRect, menuBar: CGFloat) -> CGFloat {
    min(visible.maxY, screen.maxY - menuBar)
  }

  /// 鼠标停在哪一条上才滑下来：面板上沿到屏幕顶边那一条，也就是菜单栏（自动隐藏时是它让出来的那一条）
  static func strip(screen: CGRect, visible: CGRect, menuBar: CGFloat) -> CGRect {
    let top = top(screen: screen, visible: visible, menuBar: menuBar)
    return CGRect(x: screen.minX, y: top, width: screen.width, height: max(screen.maxY - top, 1))
  }

  /// 那一条上哪一段算（2026-12-14 拍板 D1；2026-12-17 用户「整个刘海的左侧都可以触发」）：左半边是从屏幕左边到刘海
  /// （没有刘海的屏到正中），右半边是刘海到屏幕右边——右边是菜单栏图标，常去点，默认用左边；整条是原来的样子；
  /// 不用悬停时哪儿都不算。去点左边的 App 菜单不会叫出来：点了这一趟就不出，划过去不停也不出（Clothesline.pressed / stillness）。
  /// 原来的「正中三分之一」在刘海屏上大半是刘海，再让出岛的耳朵就只剩两条窄缝，不好碰到
  static func zone(strip: CGRect, notch: CGRect?, reveal: Prefs.ClotheslineReveal) -> CGRect? {
    let left = min(max(notch?.minX ?? strip.midX, strip.minX), strip.maxX)
    let right = min(max(notch?.maxX ?? strip.midX, strip.minX), strip.maxX)
    return switch reveal {
    case .left: CGRect(x: strip.minX, y: strip.minY, width: left - strip.minX, height: strip.height)
    case .right: CGRect(x: right, y: strip.minY, width: strip.maxX - right, height: strip.height)
    case .whole: strip
    case .off: nil
    }
  }

  /// 该滑下来吗：鼠标在那一段上，而且不在岛占着的那一块上——刘海、挂着活动时两边的耳朵都是刘海岛的（点刘海是叫那一张
  /// 出来，停在耳朵上是展开活动，mac-whisker §5 S2；原来只让出刘海，停在耳朵上岛和绳子一起出来）。notch 定左右半边的
  /// 分界，island 是此刻岛占着的（含耳朵）
  static func wantsShow(
    mouse: CGPoint, strip: CGRect, notch: CGRect?, island: CGRect?,
    reveal: Prefs.ClotheslineReveal
  ) -> Bool {
    guard let zone = zone(strip: strip, notch: notch, reveal: reveal),
      NSMouseInRect(mouse, zone, false)
    else { return false }
    return !(island.map { NSMouseInRect(mouse, $0, false) } ?? false)
  }

  /// 指针离停下来的那一点不超过这么远还算停着（点）：「停」是真的停住，挪远了重新计时——原来进到那一条 0.3 秒后
  /// 还在就出，沿着菜单栏划过去、去点菜单都会叫出来（2026-12-14）
  static let stillness: CGFloat = 6

  static func isResting(at point: CGPoint, since anchor: CGPoint) -> Bool {
    hypot(point.x - anchor.x, point.y - anchor.y) <= stillness
  }

  /// 还算不算在绳子这儿（滑下来之后按鼠标位置决定收不收）：在面板上（外扩 4 点）、或者还在菜单栏那一条上。
  /// 面板紧贴在那一条下面，所以不用像程序坞预览那样再架一座桥
  static func keepsOpen(mouse: CGPoint, panel: CGRect, strip: CGRect) -> Bool {
    NSMouseInRect(mouse, panel.insetBy(dx: -4, dy: -4), false) || NSMouseInRect(mouse, strip, false)
  }

  /// 鼠标离开之后的倒计时：离开满 delay 秒才收，回来就重新算（C1 是 0.4 秒）。
  /// 程序坞预览那边有一份同样的（DockPreviewLayout.Linger，0.3 秒）：两族各管各的时机，不互相依赖
  struct Linger: Equatable {
    static let delay: TimeInterval = 0.4
    private(set) var leftAt: TimeInterval?

    /// 这一刻在不在这儿；返回 true = 该收了
    mutating func update(inside: Bool, now: TimeInterval) -> Bool {
      guard !inside else {
        leftAt = nil
        return false
      }
      guard let leftAt else {
        self.leftAt = now
        return false
      }
      return now - leftAt >= Self.delay
    }
  }

  /// 挂上去之后至少亮这么久（看得见它落在哪），之后鼠标不在上面就照常收
  static let pegHold: Duration = .milliseconds(2500)
  /// 飞过来那张的角标在绳子上停多久（弹出来之后）；还没弹（复制 / 存储没完）时绳子最多等多久不收
  static let badgeHold: Duration = .milliseconds(1300)
  static let badgeWait: Duration = .seconds(8)
  /// 接住时历史还没记好、先挂的占位最多等多久：再记不上（写盘失败、复制没成）就取下
  static let placeholderLimit: Duration = .seconds(15)
  /// 收起时整块滑回菜单栏后面多久（缓入，拍板 D5）
  static let tuckDuration: Double = 0.2
  /// 看鼠标在哪的间隔（同程序坞预览）
  static let watchInterval: TimeInterval = 0.1
}
