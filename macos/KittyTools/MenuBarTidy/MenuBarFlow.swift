// 菜单栏收纳「什么时候收、什么时候展开」的判断（2026-12-30 从 MenuBarTidy 拆出来，PLAN §10「菜单栏收纳」）。
// 纯值类型：不碰 AppKit、不读偏好、不起定时器。MenuBarTidy 走每一步之前把此刻的情况填进来（act），走完照它说的办：
// 状态换了就重套菜单栏，timer 换了就重新排自动收回。
// 改这里的规矩之前先看 MenuBarFlowTests：它把能做的事按任何先后全走一遍，每走到一处都让事情自己了结，看停的地方对不对。
//
// 露到哪一步由三样东西定，取露得最多的那个：用户自己点到的那一步（按「展开后自动收回」会过期）、条件满足要露的（按条件露出、
// 接着外接屏）、Kitty 临时全露出来的（⌘ 拖、开始用麦克风、挪图标、从面板点开；用完回到原来那一步）。

import Foundation

nonisolated struct MenuBarFlow: Hashable, Sendable {
  typealias State = MenuBarSections.State

  /// 露到哪一步；held：条件满足撑着的（全露着时是收的时候留在「展开」，heldBelow）
  struct Step: Hashable, Sendable {
    var state: State
    var held: Bool
  }

  /// 为了点一个图标从 to 展开成了 from：还回去以后回到 to（中间用户自己换过就不管）
  struct Undo: Hashable, Sendable {
    var from: State
    var to: Step
  }

  /// 过 seconds 秒收回，那时菜单栏得没人在用；settling：连着这么多次（隔 0.25 秒）都收得了才收，0 = 当场收（悬停露出来的：指针
  /// 在菜单栏边上晃一下不算离开）。id 每排一次换一个，MenuBarTidy 照它认要不要重新计时
  struct Timer: Hashable, Sendable {
    var seconds: Int
    var settling = 0
    var id: Int
  }

  /// 只增不减，插件停了也接着数：还没走完的那几趟照它认自己过没过时
  struct Count: Hashable, Sendable {
    /// 换过几次状态（不管换没换样子，MenuBarTidy 照它认要不要重套菜单栏）
    var moves = 0
    /// 其中不是 Kitty 临时露的：挪图标、点开图标的那一两秒里用户自己换过的，完了就不回到原来那一步
    var changes = 0
    /// 排过几次自动收回（Timer.id）
    var timers = 0
  }

  // MARK: 此刻的情况（走每一步之前由 MenuBarTidy.act 填）

  /// 「展开后自动收回」：几秒，0 = 不自动收回，MenuBarSections.rehideOnClick = 点别处时
  var rehide = 0
  /// 15–26 演示模式：最多能露到哪一步（再往下露，要藏的 App 就跟着出来了：那边只能整段露）
  var limit = State.expandedAll
  /// 收不起来（别的收纳工具在跑……）：条件、外接屏先不替他露
  var isBlocked = false
  /// 27 白名单方式：别的 App 正用着麦克风 / 摄像头，收起来的话系统的提示也跟着没了
  var isCapturing = false

  // MARK: 走到哪了

  private(set) var state = State.collapsed
  var count = Count()
  /// Kitty 自己全部露出来的（麦克风开始用、按住 ⌘ 拖）：用完回到哪一步
  private(set) var returnsTo: Step?
  /// 从面板点开着一个图标、为了它露出来的那一段：还图标时收回到哪。用户又换过状态就没有了
  private(set) var undo: Undo?
  /// 因为条件满足展开着（条件不满足了再收）；上一秒满足的（只在新满足时展开）
  private(set) var conditionHeld = false
  private(set) var lastMet: Set<String> = []
  /// 露着的那一段是 Kitty 自己展开的（条件满足、刚打开的 App），或用户展开过、按设置早该收了：条件不满足了马上收，中间临时露出来
  /// 过（⌘ 拖、挪图标）的用完也直接收。用户自己展开的照他设的自动收回
  private(set) var conditionOpened = false
  /// 全部露着（或为了挪图标临时收着），条件也还要撑着「展开」：收的时候回到那一步
  private(set) var heldBelow = false
  /// 「接着外接屏时不收起」：开着它、接着外接屏（上一次看到的）；此刻由它撑着露出来（自己点了收起就放手，到下次接上为止）
  private(set) var external = false
  private(set) var staysOpen = false
  /// 一键还原过（15–26 是全部露出来）：点别处、切换 App 时不收回，直到用户自己再点收起、展开
  private(set) var restored = false
  /// 这一阵子在用着麦克风 / 摄像头时用户自己收过了：不再撑着、不再说（capturingHolds）
  private(set) var captureDismissed = false

  /// 排着的自动收回；nil = 没排
  var timer: Timer?
  /// 上一次排（或决定不排）时照的「展开后自动收回」；nil：不看设置、到点就收（切换 App、条件不满足了、刚打开的 App）
  private(set) var rehideSetting: Int?
  /// 「点别处时」收回：露着时听鼠标
  private(set) var watchesClicks = false

  var step: Step { Step(state: state, held: conditionHeld || heldBelow) }

  /// 有 App 在用麦克风 / 摄像头：不自动收回，系统的隐私提示一直看得见；自己点收起照收（2026-12-19 用户「都按推荐」）。收过一次就
  /// 不再撑，到没有 App 在用为止：听写、降噪这类整天占着麦克风的，不然再也不自动收回、每收一次说一遍（Hidden Bar #477、#523）
  var capturingHolds: Bool { isCapturing && !captureDismissed }

  func allows(_ next: State) -> Bool {
    switch limit {
    case .expandedAll: true
    case .expanded: next != .expandedAll
    case .collapsed: next == .collapsed
    }
  }

  /// 插件停了：回到收着、什么都不撑
  mutating func reset() {
    let count = count
    self = Self()
    self.count = count
  }

  // MARK: 换一步

  /// 换到 next；演示模式拦住了返回 false、什么都不变。temporary：Kitty 临时露的、用完要回去（back）：原来那一步是不是早该收了
  /// （conditionOpened）留着
  @discardableResult mutating func move(to next: State, temporary: Bool = false) -> Bool {
    guard allows(next) else { return false }
    count.moves += 1
    // 借着图标时又换了状态：听这一次的，还图标时不再收回点开时露出来的那一段
    undo = nil
    if !temporary { count.changes += 1 }
    // 条件撑着的接着撑，不然过几秒就收了，条件还满足着却不再展开；用户收到底的不撑了
    let held = conditionHeld || heldBelow
    heldBelow = held && (next == .expandedAll || temporary)
    conditionHeld = held && next == .expanded && !temporary
    if !heldBelow, !temporary { conditionOpened = false }
    returnsTo = nil
    if next == .collapsed, state != .collapsed, capturingHolds { captureDismissed = true }
    if next == .collapsed, !temporary { staysOpen = false }
    if !temporary { restored = false }
    state = next
    if next == .collapsed {
      timer = nil
      watchesClicks = false
    } else {
      scheduleRehide()
      if conditionHeld { timer = nil }
    }
    return true
  }

  /// 指针露出来的（悬停、往下拉）。悬停的：指针离开菜单栏满 1 秒就收，不等「展开后自动收回」那么久（同面板；选了不自动收回的照旧
  /// 一直露着）
  mutating func expandByPointer(hovering: Bool) -> Bool {
    guard move(to: .expanded) else { return false }
    if hovering, rehide != 0, !conditionHeld { collapseWhenIdle(after: 0, settling: 4) }
    return true
  }

  /// Kitty 自己全部露出来（麦克风开始用、按住 ⌘ 拖）：用完回到原来那一步。原来一律收到底，「不自动收回」时又一直露着
  mutating func expandForNow() {
    guard state != .expandedAll else { return }
    let previous = undo?.to ?? step
    guard move(to: .expandedAll, temporary: true) else { return }
    returnsTo = previous
    scheduleRehide()
  }

  /// 刚打开的 App 的图标收着：露 8 秒
  mutating func peek(at next: State) -> Bool {
    guard move(to: next) else { return false }
    conditionOpened = true
    collapseWhenIdle(after: 8)
    return true
  }

  /// 一键还原（15–26 图标归哪段看位置，只能全部露出来）：一直露着，不自动收回
  mutating func restore() -> Bool {
    let moved = move(to: .expandedAll)
    timer = nil
    restored = true
    return moved
  }

  /// 演示模式开着、露着的里面有要藏的 App：收到底。条件、外接屏撑着的，演示模式关了由它们再露出来
  mutating func hideForPresenting() {
    guard !allows(state) else { return }
    let (held, stays) = (step.held, staysOpen)
    move(to: .collapsed)
    if held { lastMet = [] }
    staysOpen = stays
  }

  /// 回到原来那一步；条件撑着的，条件这时还满足才接着撑。早该收了的，没有条件撑着就直接收（全露着的只有挪图标时才回得去，那边
  /// 照 Errand）；接着外接屏的留在「展开」
  private mutating func back(to step: Step) {
    let holds = step.held && !lastMet.isEmpty
    let opened = conditionOpened
    var next = opened && !holds && step.state == .expanded ? .collapsed : step.state
    let stays = staysOpen && next == .collapsed
    if stays { next = .expanded }
    guard move(to: next) else {
      // 演示模式这会儿不让露：关了再由条件露出来
      if step.held { lastMet = [] }
      heldBelow = false
      undo = nil
      return
    }
    if stays { conditionOpened = true }
    guard holds else { return }
    conditionOpened = opened
    if next == .expandedAll {
      heldBelow = true
    } else {
      conditionHeld = true
      timer = nil
    }
  }

  // MARK: 自动收回

  /// 露着时按设置排上自动收回。Kitty 自己露出来的，选了「不自动收回」也要回去：用户没让它一直露着
  private mutating func scheduleRehide() {
    if rehide > 0 || returnsTo != nil {
      collapseWhenIdle(after: rehide > 0 ? rehide : 10)
    } else {
      timer = nil
    }
    watchesClicks = rehide == MenuBarSections.rehideOnClick
    rehideSetting = rehide
  }

  private mutating func collapseWhenIdle(after seconds: Int, settling: Int = 0) {
    count.timers += 1
    timer = Timer(seconds: seconds, settling: settling, id: count.timers)
    rehideSetting = nil
  }

  /// 到点了、这时也没人在用菜单栏
  mutating func timerFired() {
    timer = nil
    // 用户点到的那一步到期了：往后只剩条件、外接屏撑着
    if returnsTo == nil { conditionOpened = true }
    if heldBelow { return back(to: Step(state: .expanded, held: true)) }
    if let returnsTo { return back(to: returnsTo) }
    // 接着外接屏：留在「展开」
    if staysOpen, state == .expanded { return }
    back(to: Step(state: .collapsed, held: false))
  }

  /// 切换 App、点了别处、拔掉外接屏：收到底。条件撑着的那一步还得留着，等条件不满足了再收
  mutating func collapseSoon() {
    guard state != .collapsed, !restored else { return }
    conditionOpened = true
    guard !conditionHeld else { return }
    if returnsTo?.held != true { returnsTo = nil }
    collapseWhenIdle(after: 0)
  }

  /// 「展开后自动收回」换了：正露着的也照新的来，一键还原过的也一样
  mutating func rehideChanged() {
    guard let rehideSetting, rehideSetting != rehide, state != .collapsed, !conditionHeld else {
      return
    }
    restored = false
    scheduleRehide()
  }

  // MARK: 撑着的

  /// 「接着外接屏时不收起」：接上（或刚打开开关）就露出来、不自动收，拔掉收回；自己收起的照收，到下次接上为止。每秒看一次。
  /// isBusy：正挪着、借着图标，或者面板开着
  mutating func holdForDisplay(_ wants: Bool, isBusy: Bool) {
    if wants != external {
      external = wants
      staysOpen = wants
      if !wants { collapseSoon() }
    }
    guard staysOpen, state == .collapsed, !isBlocked, !isBusy else { return }
    if move(to: .expanded) { conditionOpened = true }
  }

  /// 15–26：条件新满足的 App 在收起那段里就整段展开（始终隐藏的不动），满足过的都不满足了收回——只收自己展开的，用户中间收起过就
  /// 不管；被演示模式挡住的静静跳过（评审：不然每秒弹一次岛）。met：此刻满足条件的 App；eligible：其中图标收着的；
  /// isBusy：正挪着、借着图标
  mutating func holdForConditions(met: Set<String>, eligible: Set<String>, isBusy: Bool) {
    guard !isBusy else {
      // 先不动，只记下谁不满足了：中间断过、又满足的算新满足
      lastMet.formIntersection(met)
      return
    }
    let fresh = eligible.subtracting(lastMet)
    lastMet = eligible
    if !fresh.isEmpty {
      // 已经露着的也由它撑住，不然过几秒照样收回去、条件还满足着却不再展开
      let opens = state != .expanded
      if !isBlocked, state == .expandedAll {
        if !heldBelow, returnsTo?.state != .expanded { conditionOpened = true }
        heldBelow = true
      } else if !isBlocked, !opens || move(to: .expanded) {
        timer = nil
        if opens { conditionOpened = true }
        conditionHeld = true
      } else {
        // 这会儿露不出来（别的收纳工具在跑、演示模式拦着）：不算露过，能露了再露
        lastMet.subtract(fresh)
      }
    } else if eligible.isEmpty {
      heldBelow = false
      guard conditionHeld else { return }
      conditionHeld = false
      if conditionOpened { collapseWhenIdle(after: 0) } else { scheduleRehide() }
    }
  }

  /// 没有 App 在用麦克风 / 摄像头了：下次开始用时照常撑着、照常说
  mutating func captureEnded() { captureDismissed = false }

  // MARK: 挪图标（设置页换排、⌘ 拖跑了位的挪回去）

  /// 挪一个图标的那几秒：完了回到哪
  struct Errand: Hashable, Sendable {
    fileprivate(set) var original: Step
    /// 早该收了的（due）挪完就收；一键还原过的挪完还是一直露着
    fileprivate(set) var due: Bool
    fileprivate(set) var restored: Bool
    /// 开始时的 count.changes；挪的正是借出来的那个：它那一段收回到哪
    var mark: Int
    fileprivate(set) var undo: Undo?
  }

  mutating func beginErrand() -> Errand {
    defer { undo = nil }
    return Errand(
      original: undo?.to
        ?? returnsTo.map { heldBelow ? Step(state: .expanded, held: true) : $0 } ?? step,
      due: timer != nil && rehideSetting == nil, restored: restored,
      mark: count.changes,
      undo: undo)
  }

  /// 两条线在刘海后面：先收起，在屏幕外挪
  mutating func collapseForErrand() { move(to: .collapsed, temporary: true) }

  /// 在屏幕外没挪成：全部露出来再挪
  mutating func expandForErrand() -> Bool {
    guard move(to: .expandedAll, temporary: true) else { return false }
    timer = nil
    return true
  }

  /// 中间用户自己换过状态的听他的；挪的正是借出来的那个、没挪成的，还的时候再收
  mutating func endErrand(_ errand: Errand, succeeded: Bool) {
    if !succeeded { undo = count.changes == errand.mark ? errand.undo : nil }
    guard count.changes == errand.mark, !canFinish else { return }
    if state != errand.original.state {
      // 为了挪它收起的、全露出来的，或点开它时露出来的
      back(to: errand.original)
    } else if state == .expandedAll, timer == nil {
      // 挪的时候停下的自动收回接着走
      scheduleRehide()
    }
    guard state == .expandedAll else { return }
    if errand.due { collapseWhenIdle(after: 0) }
    if errand.restored {
      timer = nil
      restored = true
    }
  }

  // MARK: 从面板点开（15–26 只借一个没借成：露出它那一段在原处点）

  /// 露出来的那一段；用户自己又换过状态（count.changes 变了）就不算数了
  struct Reveal: Hashable, Sendable {
    var mark: Int
    fileprivate(set) var undo: Undo?
  }

  /// nil = 演示模式不让露
  mutating func reveal(_ shown: State) -> Reveal? {
    let reveal = Reveal(
      mark: count.changes, undo: shown == state ? nil : Undo(from: shown, to: step))
    guard reveal.undo != nil else { return reveal }
    guard move(to: shown, temporary: true) else { return nil }
    timer = nil
    return reveal
  }

  /// 还算不算数：是为它露出来的，中间用户没换过
  func isCurrent(_ reveal: Reveal) -> Bool { reveal.undo != nil && reveal.mark == count.changes }

  /// 点着了：还图标时再收回
  mutating func keep(_ reveal: Reveal) { undo = isCurrent(reveal) ? reveal.undo : nil }

  /// 没点着：马上收回
  mutating func drop(_ reveal: Reveal) {
    guard isCurrent(reveal) else { return }
    finish(reveal.undo)
  }

  /// 图标在还了：点开时露出来的那一段收不收得回（露着的还是那一步）
  var canFinish: Bool { undo.map { $0.from == state } ?? false }

  /// 还图标时先把那一段收回去
  mutating func finish() {
    let undo = undo
    self.undo = nil
    finish(undo)
  }

  private mutating func finish(_ undo: Undo?) {
    if let undo, state == undo.from { back(to: undo.to) }
  }
}
