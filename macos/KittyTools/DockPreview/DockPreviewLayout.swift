// 程序坞预览面板的尺寸、位置和「还算不算在面板附近」（第九族第 2 批，拍板 C5；纯函数，配单测 DockPreviewTests）：
// 缩略图高 140 点、宽按窗口比例（夹在 80…260）；沿程序坞的方向排一排（程序坞在下面就横排，在左右两边就竖排），
// 放不下先把缩略图一起缩（最小高 90），还放不下就换行（往屏幕里面多排几排）；排满这块屏还放不下的不列。不用滚动：
// 面板从不当 key，滚动视图里的点击、只有竖滚轮的鼠标都靠不住（评审 M5 M6）。没有屏幕录制授权时缩略图换成一块
// 140 × 76 的图标位（拍板 A2：只列图标和标题）。面板贴着图标那一边，夹进那块屏里（内缩 8）；**压住程序坞自己的名字提示**：
// 往图标框里压 6 点、至少和提示一样宽（gap、labelWidth，用户 2026-10-23 手测报的重叠）。

import AppKit

enum DockPreviewLayout {
  /// 程序坞在屏幕的哪一边（偏好 com.apple.dock 的 orientation；没有就是下面）
  enum Edge: Equatable {
    case bottom, left, right

    init(orientation: String?) {
      switch orientation {
      case "left": self = .left
      case "right": self = .right
      default: self = .bottom
      }
    }

    /// 缩略图横着排（程序坞在下面）
    var isHorizontal: Bool { self == .bottom }
  }

  static let thumbHeight: CGFloat = 140
  static let minimumThumbHeight: CGFloat = 90
  static let thumbWidths: ClosedRange<CGFloat> = 80...260
  /// 没有屏幕录制授权时的图标位（32 点的图标居中，下面还放得下角标、不叠在一起）
  static let compactThumb = CGSize(width: 140, height: 76)
  /// 面板四周（玻璃 / 毛玻璃的内边距）
  static let padding: CGFloat = 10
  /// 面板顶上一行：App 图标 + 名字
  static let headerHeight: CGFloat = 26
  /// 一张卡片四周（悬停的浅灰底就是这么大）
  static let cardPadding: CGFloat = 6
  /// 缩略图到标题、标题一行
  static let titleGap: CGFloat = 4
  static let titleHeight: CGFloat = 15
  /// 卡片之间、排和排之间
  static let spacing: CGFloat = 4
  /// 面板离图标框的距离：负的 = 压进图标框里。程序坞的名字提示画在它自己那块窗口里（层级 20，面板在 25），三角尖在看得见的
  /// 图标上方约 8 点、气泡顶约 39 点；程序坞给的图标框比看得见的图标高出约 13.5 点（2026-10-23 本机 macOS 27、程序坞在下面、
  /// 没开放大，悬停时屏上截图量的）。离图标框 +6 时面板底边在图标上方 20 点，三角和气泡下沿从缝里露出来，看着像叠在一起；
  /// 压进 6 点，底边在图标上方约 7.5 点，正好盖过三角尖、碰不到图标（同 DockDoor 往程序坞里压 20 点、Wins 贴着图标的做法）。
  /// ponytail: 左右两边的程序坞、开着放大时没量过，照同一个数（HANDTEST「程序坞预览手测」11）；露出来了再分开量
  static let gap: CGFloat = -6

  /// 程序坞名字提示的宽：14 点系统字的 App 名 + 左右各约 13.5 点（同上量的：「DeepSeek Harness」字宽 122.5、气泡 149）。
  /// 面板至少这么宽（再各多 4 点），不然提示会从两边露出来
  static func labelWidth(_ title: String) -> CGFloat {
    let text = (title as NSString).size(withAttributes: [.font: NSFont.systemFont(ofSize: 14)])
    return (text.width + 27 + 8).rounded(.up)
  }
  /// 面板离屏幕边
  static let screenInset: CGFloat = 8
  /// 没有屏幕录制授权时最底下那行说明
  static let noteHeight: CGFloat = 20

  /// 排好的样子
  struct Plan: Equatable {
    /// 列出来的每一扇的缩略图框（点）；窗口太多、排满这块屏还放不下时比窗口少，多的不列
    var thumbs: [CGSize]
    /// 每一排是 thumbs 里的哪几张（沿程序坞的方向排，排满了另起一排）
    var lines: [Range<Int>]
    /// 卡片那一块的长宽
    var content: CGSize
    var panel: CGSize
  }

  /// 一张缩略图的框：高 height，宽按窗口比例夹在 thumbWidths 里（跟着 height 等比缩）
  static func thumb(for window: CGSize, height: CGFloat) -> CGSize {
    let scale = height / thumbHeight
    let ratio = window.height > 0 ? window.width / window.height : 1
    let width = min(
      max(height * ratio, thumbWidths.lowerBound * scale), thumbWidths.upperBound * scale)
    return CGSize(width: width.rounded(), height: height)
  }

  /// 一张卡片（缩略图 + 标题 + 四周）；titled = false 不带标题那一行（窗口切换器「卡片下面写窗口标题」关掉时）
  static func card(_ thumb: CGSize, titled: Bool = true) -> CGSize {
    CGSize(
      width: thumb.width + cardPadding * 2,
      height: thumb.height + (titled ? titleGap + titleHeight : 0) + cardPadding * 2)
  }

  /// 排：along 是沿程序坞方向能用的长度（下面：屏宽；左右：可见区的高），across 是往屏幕里能用的长度（下面：图标上沿
  /// 到可见区顶；左右：图标外沿到屏幕另一边）；compact = 没有屏幕录制授权（图标位 + 最底下一行说明）。
  /// height / minimumHeight：缩略图从多高起排、一排放不下时最多缩到多矮（窗口切换器的大小档位，2026-12-15）
  static func plan(
    _ windows: [CGSize], edge: Edge, along: CGFloat, across: CGFloat, compact: Bool = false,
    minimumWidth: CGFloat = 0, height startHeight: CGFloat = thumbHeight,
    minimumHeight: CGFloat = minimumThumbHeight, titled: Bool = true
  ) -> Plan {
    func card(_ thumb: CGSize) -> CGSize { Self.card(thumb, titled: titled) }
    let horizontal = edge.isHorizontal
    let note = compact ? noteHeight : 0
    // 面板上不放卡片的那部分：沿程序坞方向、往屏幕里方向各多少（顶上那行和说明总在上下）
    let chromeAlong = horizontal ? padding * 2 : padding * 2 + headerHeight + note
    let chromeAcross = horizontal ? padding * 2 + headerHeight + note : padding * 2
    func alongSize(_ size: CGSize) -> CGFloat { horizontal ? size.width : size.height }
    func acrossSize(_ size: CGSize) -> CGFloat { horizontal ? size.height : size.width }
    func lineLength(_ cards: ArraySlice<CGSize>) -> CGFloat {
      cards.map(alongSize).reduce(0, +) + spacing * CGFloat(max(cards.count - 1, 0))
    }
    func thumbs(_ height: CGFloat) -> [CGSize] {
      compact
        ? Array(repeating: compactThumb, count: windows.count)
        : windows.map { thumb(for: $0, height: height) }
    }

    // 一排：缩略图一点点缩，放得下为止（到下限就不缩了）
    var height = startHeight
    var sized = thumbs(height)
    while !compact, height > minimumHeight,
      lineLength(sized.map(card)[...]) + chromeAlong > along
    {
      height -= 1
      sized = thumbs(height)
    }
    let cards = sized.map(card)

    // 还放不下就换行（一张也放不下的也自己占一排）
    let room = max(along - chromeAlong, 0)
    var lines: [Range<Int>] = []
    var start = 0
    for index in cards.indices where index > start {
      if lineLength(cards[start...index]) > room {
        lines.append(start..<index)
        start = index
      }
    }
    if !cards.isEmpty { lines.append(start..<cards.count) }

    // 往屏幕里排满了：后面几排不列（ponytail: 一块屏最小高 90 时能排几十扇，更多的窗口少见；要全列再加一张「还有 N 扇」）
    func thickness(_ line: Range<Int>) -> CGFloat { cards[line].map(acrossSize).max() ?? 0 }
    func depth(_ lines: [Range<Int>]) -> CGFloat {
      lines.map(thickness).reduce(0, +) + spacing * CGFloat(max(lines.count - 1, 0))
    }
    while lines.count > 1, depth(lines) + chromeAcross > across { lines.removeLast() }
    let shown = lines.last?.upperBound ?? 0

    let longest = lines.map { lineLength(cards[$0]) }.max() ?? 0
    let content =
      horizontal
      ? CGSize(width: longest, height: depth(lines)) : CGSize(width: depth(lines), height: longest)
    // 至少和程序坞的名字提示一样宽（盖住它），夹在这一边能用的长度里；卡片在里面居中
    let widest = horizontal ? along : CGFloat.infinity
    let panel = CGSize(
      width: max(content.width + padding * 2, min(minimumWidth, widest)),
      height: content.height + headerHeight + padding * 2 + note)
    return Plan(thumbs: Array(sized.prefix(shown)), lines: lines, content: content, panel: panel)
  }

  /// 面板左下角（AppKit 全局坐标）：贴着图标朝屏幕里的那一边，居中对着图标，夹进 screen（这块屏的 frame；
  /// 左右两边时竖着夹进可见区 visible，不压菜单栏）
  static func origin(panel: CGSize, item: CGRect, edge: Edge, screen: CGRect, visible: CGRect)
    -> CGPoint
  {
    func clamp(_ value: CGFloat, _ low: CGFloat, _ high: CGFloat) -> CGFloat {
      max(low, min(value, max(low, high)))
    }
    switch edge {
    case .bottom:
      return CGPoint(
        x: clamp(
          item.midX - panel.width / 2, screen.minX + screenInset,
          screen.maxX - screenInset - panel.width),
        y: item.maxY + gap)
    case .left, .right:
      let x = edge == .left ? item.maxX + gap : item.minX - gap - panel.width
      return CGPoint(
        x: x,
        y: clamp(
          item.midY - panel.height / 2, visible.minY + screenInset,
          visible.maxY - screenInset - panel.height))
    }
  }

  /// 这一边能用多长、往屏幕里能用多深（plan 的 along / across）
  /// ⌘Tab 切换器上方留的缝（2026-11-06 拍板 C5）：面板对着切换器那一排居中、底边在它上面这么远
  static let switcherGap: CGFloat = 12

  /// 把切换器那一排当成「图标」时用的框：往上加高，让按程序坞在下面摆（origin 的 .bottom，item.maxY + gap）时面板底边
  /// 正好在切换器上面 switcherGap（程序坞那边的 gap 是负的，要压住程序坞的名字提示；切换器没有提示）。纯函数，配单测
  static func switcherAnchor(_ list: CGRect) -> CGRect {
    CGRect(
      x: list.minX, y: list.minY, width: list.width, height: list.height + switcherGap - gap)
  }

  static func room(item: CGRect, edge: Edge, screen: CGRect, visible: CGRect) -> (
    along: CGFloat, across: CGFloat
  ) {
    switch edge {
    case .bottom:
      return (screen.width - screenInset * 2, visible.maxY - screenInset - (item.maxY + gap))
    case .left:
      return (visible.height - screenInset * 2, screen.maxX - screenInset - (item.maxX + gap))
    case .right:
      return (visible.height - screenInset * 2, item.minX - gap - (screen.minX + screenInset))
    }
  }

  /// 图标在哪块屏：中心落在哪块屏里就是哪块，都不在（自动隐藏的程序坞正在滑出来）就挑离得最近的
  static func screenIndex(for item: CGRect, in screens: [CGRect]) -> Int? {
    let center = CGPoint(x: item.midX, y: item.midY)
    func distance(_ rect: CGRect) -> CGFloat {
      let dx = max(rect.minX - center.x, 0, center.x - rect.maxX)
      let dy = max(rect.minY - center.y, 0, center.y - rect.maxY)
      return (dx * dx + dy * dy).squareRoot()
    }
    return screens.indices.min { distance(screens[$0]) < distance(screens[$1]) }
  }

  // MARK: 程序坞滑出、滑回（自动隐藏、全屏 App 里推到屏幕边）

  /// 图标贴着屏幕边的那一侧离屏幕边多远（往屏幕里为正，负的 = 还有一截在屏幕外）。程序坞滑动时只有它在变：
  /// 开着放大时图标是往屏幕里长的，这一侧不动，所以拿它判断「还在不在滑」，不会被放大搅乱
  static func reveal(of item: CGRect, edge: Edge, screen: CGRect) -> CGFloat {
    switch edge {
    case .bottom: item.minY - screen.minY
    case .left: item.minX - screen.minX
    case .right: screen.maxX - item.maxX
    }
  }

  /// 图标大半露在屏幕上：藏着的程序坞停在屏幕外也是一动不动，那不算停稳；滑走了的图标也不再算「鼠标停着的地方」
  static func isShown(_ item: CGRect, edge: Edge, screen: CGRect) -> Bool {
    reveal(of: item, edge: edge, screen: screen)
      > -(edge.isHorizontal ? item.height : item.width) / 2
  }

  /// 还在屏幕外的图标挪回它那块屏里：大致就是程序坞滑出来停稳的位置（差几点）。点图标收起（DockClick）用的是选中那一刻的框，
  /// 自动隐藏的程序坞那时可能还没露头；它每点一下都要认，不为这个再读一次程序坞
  static func pulledIn(_ item: CGRect, screens: [CGRect]) -> CGRect {
    guard let index = screenIndex(for: item, in: screens) else { return item }
    let screen = screens[index]
    return CGRect(
      x: max(screen.minX, min(item.minX, screen.maxX - item.width)),
      y: max(screen.minY, min(item.minY, screen.maxY - item.height)),
      width: item.width, height: item.height)
  }

  /// 程序坞滑完没有：一次次喂图标现在的位置，露在屏幕上、连着 quiet 秒没动才算停稳。滑动中辅助功能给的是动画走到一半的
  /// 位置，照它摆面板就偏低、压在图标上（2026-12-25 用户报；DockDoor #483、PR #1765 同一件事，那边量的约滑 0.3 秒）。
  /// 从收到「停在哪个图标」那一刻的位置开始算，所以程序坞本来就停着时到点第一次读就算停稳，一点不多等
  struct Settling: Equatable {
    /// 要比一帧长：滑到一半偶尔会有一帧不动（DockDoor PR #1765）
    static let quiet: TimeInterval = 0.03
    private var reveal: CGFloat
    private var since: TimeInterval

    init(reveal: CGFloat, now: TimeInterval) {
      self.reveal = reveal
      since = now
    }

    mutating func update(reveal: CGFloat, isShown: Bool, now: TimeInterval) -> Bool {
      if abs(reveal - self.reveal) >= 0.5 {
        self.reveal = reveal
        since = now
      }
      return isShown && now - since >= Self.quiet
    }
  }

  // MARK: 鼠标在哪

  /// 鼠标在不在这个图标上（外扩 slack）。一直补到屏幕边：图标的框离屏幕边还有 5 点（2026-12-25 本机 27.3），
  /// 鼠标顶在屏幕最边上时程序坞照样选中它——叫出自动隐藏的程序坞就是这么推的，原来不算在图标上，弹出 0.3 秒就收了
  static func hovers(
    _ mouse: CGPoint, over item: CGRect, edge: Edge, screen: CGRect, slack: CGFloat = 2
  ) -> Bool {
    let rim =
      switch edge {
      case .bottom: CGRect(x: item.minX, y: screen.minY, width: item.width, height: 0)
      case .left: CGRect(x: screen.minX, y: item.minY, width: 0, height: item.height)
      case .right: CGRect(x: screen.maxX, y: item.minY, width: 0, height: item.height)
      }
    return item.union(rim).insetBy(dx: -slack, dy: -slack).contains(mouse)
  }

  /// 鼠标还算不算在预览附近：在面板上（外扩 4 点）、在图标上，或者在图标和面板之间那道缝里
  /// （图标那么宽、从图标边到面板边）。弹着时按它决定收不收，不看追踪区的进出（面板改尺寸、淡出时进出事件会丢）
  /// item：图标**现在**的框（不在面板上才读）——鼠标挪进面板后自动隐藏的程序坞会自己滑走，图标原来那块空地不再算
  /// pending：鼠标停着、还等着换过去的那个图标（顺着程序坞划过去时它也算在附近，面板不收）
  static func keepsOpen(
    mouse: CGPoint, panel: CGRect, item: @autoclosure () -> CGRect, edge: Edge, screen: CGRect,
    pending: @autoclosure () -> CGRect? = nil
  ) -> Bool {
    if panel.insetBy(dx: -4, dy: -4).contains(mouse) { return true }
    let item = item()
    if hovers(mouse, over: item, edge: edge, screen: screen)
      || pending().map({ hovers(mouse, over: $0, edge: edge, screen: screen) }) == true
    {
      return true
    }
    guard isShown(item, edge: edge, screen: screen) else { return false }
    let bridge =
      switch edge {
      case .bottom:
        CGRect(
          x: item.minX, y: item.maxY, width: item.width, height: max(panel.minY - item.maxY, 0))
      case .left:
        CGRect(
          x: item.maxX, y: item.minY, width: max(panel.minX - item.maxX, 0), height: item.height)
      case .right:
        CGRect(
          x: panel.maxX, y: item.minY, width: max(item.minX - panel.maxX, 0), height: item.height)
      }
    return bridge.insetBy(dx: -2, dy: -2).contains(mouse)
  }

  /// 弹着时换图标的计时到点：鼠标真在待换的那个图标上、又不在面板里（外扩 4 点）才换（第四轮体检 E22③）
  static func switches(
    mouse: CGPoint, pending: CGRect, panel: CGRect, edge: Edge, screen: CGRect
  ) -> Bool {
    hovers(mouse, over: pending, edge: edge, screen: screen)
      && !panel.insetBy(dx: -4, dy: -4).contains(mouse)
  }

  /// 鼠标离开预览之后的倒计时：离开满 delay 秒才收，回来就重新算
  struct Linger: Equatable {
    static let delay: TimeInterval = 0.3
    private(set) var leftAt: TimeInterval?

    /// 这一刻在不在附近；返回 true = 该收了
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
}
