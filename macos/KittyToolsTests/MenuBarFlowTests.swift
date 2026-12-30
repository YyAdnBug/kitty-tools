// 菜单栏收纳「什么时候收、什么时候展开」（MenuBarFlow）的穷举：把用户能做的、Kitty 自己会做的按任何先后全走一遍（长的事拆成开始和
// 结束两步，中间照样插得进别的），看事情都了结以后（松手、挪完、还回去、条件看过、到点收回）停的地方对不对、会不会停不下来。
// 对不对由 Wish 说：一份只记「谁要它露着」的小账，不照抄 MenuBarFlow 的写法。停错了报走法，照着就看得出是哪几步撞在一起。
// 平时几组分开走（每组少几样，约六秒）；改了 MenuBarFlow 要全放在一起走一遍（约一百零九万个状态，半分钟左右），grep「menubar-flow」：
// TEST_RUNNER_KITTY_MENUBAR_FLOW=1 xcodebuild … test -only-testing:KittyToolsTests/MenuBarFlowTests

import Foundation
import Testing

@testable import KittyTools

struct MenuBarFlowTests {
  typealias State = MenuBarSections.State

  /// 谁要它露着：取露得最多的那个，演示模式封顶
  private struct Wish: Hashable {
    /// 用户自己点到的那一步；过了「展开后自动收回」、切换 App、拔掉外接屏就没有了
    var user = State.collapsed
    /// 一键还原过：到点不收、切换 App 也不收；用户再点一下、改了「展开后自动收回」就不算了
    var restored = false
    /// 悬停露出来的：指针离开就收，不看过几秒
    var isBrief = false
    /// 条件满足撑着、外接屏撑着；上一秒条件满足着（只在新满足时撑）、外接屏接着
    var condition = false
    var seen = false
    var display = false
    var plugged = false
    /// Kitty 临时全露着，用完要回去
    var isTemporary = false

    mutating func move(to next: State) {
      user = next
      (restored, isBrief, isTemporary) = (false, false, false)
      if next == .collapsed { (condition, display) = (false, false) }
    }

    mutating func expire() {
      if !restored { user = .collapsed }
    }

    /// 到点收了。不该到点的（一键还原过、「不自动收回」）不跟着改：停的地方就对不上，查得出来
    mutating func timeOut(rehide: Int) {
      if isTemporary { isTemporary = false } else if rehide > 0 || isBrief { expire() }
    }

    /// 演示模式收的：用户点到的那一步没有了；条件、外接屏还要它露着，演示模式关了再露
    mutating func hide() {
      let (wasCondition, wasDisplay) = (condition, display)
      move(to: .collapsed)
      display = wasDisplay
      if wasCondition { seen = false }
    }

    /// 此刻要它露到哪（不算 Kitty 临时露的）
    var shown: State { user == .collapsed && (condition || display) ? .expanded : user }

    func settled(rehide: Int, limit: State) -> State {
      var wish = self
      if rehide > 0, !restored { wish.user = .collapsed }
      let state = wish.shown
      return switch (state, limit) {
      case (_, .collapsed): .collapsed
      case (.expandedAll, .expanded): .expanded
      default: state
      }
    }
  }

  private enum Activity: Hashable {
    case none
    /// 挪图标；挪的是借出来的那个
    case errand(MenuBarFlow.Errand, isLoan: Bool)
    /// 从面板点开：为它露出了那一段，还没点着
    case opening(MenuBarFlow.Reveal, State)
    /// 点着了，等它的菜单关了再还
    case lent
  }

  private enum Event: Hashable {
    // 用户。点小箭头、菜单、快捷键、点空白处、往下拉说到底都是换到哪一步
    case user(State)
    case hover
    case dragBegan, dragEnded
    case switchApp
    case rehide(Int)
    case restore
    // 这台 Mac
    case condition(Bool)
    case display(Bool)
    case presenting(State?)
    case blocked(Bool)
    case capturing(Bool)
    case appOpened(State)
    // Kitty
    case tick, timer
    /// collapses：两条线在刘海后面，先收起再挪
    case errandBegan(isLoan: Bool, collapses: Bool)
    case errandExpands
    case errandEnded(Bool)
    case openBegan(MenuBarSections.Section)
    case openEnded(Bool)
    case returned
  }

  private struct World: Hashable {
    var flow = MenuBarFlow()
    var wish = Wish()
    var rehide = 5
    var met = false
    var external = false
    /// 演示模式开着，最多露到哪一步
    var presenting: State?
    var isBlocked = false
    var isCapturing = false
    var isDragging = false
    var activity = Activity.none

    /// 正挪着、借着图标
    var isBusy: Bool { activity != .none }
    var isErrand: Bool { if case .errand = activity { true } else { false } }
    var limit: State { presenting ?? .expandedAll }

    mutating func act<Result>(_ body: (inout MenuBarFlow) -> Result) -> Result {
      flow.rehide = rehide
      flow.limit = limit
      flow.isBlocked = isBlocked
      flow.isCapturing = isCapturing
      return body(&flow)
    }

    /// 计数只比是不是同一个、等几秒不影响停在哪：归零，不然走不完
    mutating func normalize() {
      let changes = flow.count.changes
      func mark(_ mark: Int) -> Int { mark == changes ? 0 : -1 }
      switch activity {
      case .errand(var errand, let isLoan):
        errand.mark = mark(errand.mark)
        activity = .errand(errand, isLoan: isLoan)
      case .opening(var reveal, let shown):
        reveal.mark = mark(reveal.mark)
        activity = .opening(reveal, shown)
      case .none, .lent: break
      }
      flow.count = .init()
      if flow.timer != nil { flow.timer = .init(seconds: 0, id: 0) }
    }

    // MARK: 这时能做什么

    func events(in scope: Scope) -> [Event] {
      var events: [Event] = [
        .tick, .switchApp, isDragging ? .dragEnded : .dragBegan,
      ]
      // 一键还原过、正挪着图标的那一两秒里改设置的不管：挪完还是一直露着
      if !(isErrand && wish.restored) {
        events += [0, 5].filter { $0 != rehide }.map(Event.rehide)
      }
      events += [.user(.collapsed), .user(.expanded), .user(.expandedAll)]
        .filter { $0 != .user(flow.state) || flow.state == .expandedAll }
      if flow.state == .collapsed { events.append(.hover) }
      if flow.timer != nil { events.append(.timer) }
      if scope.contains(.display) { events.append(.display(!external)) }
      if scope.contains(.condition) { events.append(.condition(!met)) }
      if scope.contains(.blocked) { events.append(.blocked(!isBlocked)) }
      if scope.contains(.presenting) {
        events += [nil, .collapsed, .expanded].filter { $0 != presenting }.map(Event.presenting)
      }
      if scope.contains(.capturing) { return events + [.capturing(!isCapturing)] }

      events.append(.restore)
      if !isBusy, flow.state == .collapsed {
        events += [.appOpened(.expanded), .appOpened(.expandedAll)]
      }
      switch activity {
      case .none, .lent:
        events += [
          .errandBegan(isLoan: false, collapses: false),
          .errandBegan(isLoan: false, collapses: true),
          .openBegan(.hidden), .openBegan(.alwaysHidden),
        ]
        if activity == .lent {
          events += [
            .errandBegan(isLoan: true, collapses: false),
            .errandBegan(isLoan: true, collapses: true), .returned,
          ]
        }
      case .errand(let errand, _):
        events += [.errandEnded(true), .errandEnded(false)]
        if flow.state != .expandedAll, errand.mark == flow.count.changes {
          events.append(.errandExpands)
        }
      case .opening(_, let shown):
        events.append(.openEnded(false))
        if flow.state == shown { events.append(.openEnded(true)) }
      }
      return events
    }

    /// 演示模式刚开、或正开着：露着的里面有要藏的，收到底
    private mutating func hide() {
      let shown = flow.state
      act { $0.hideForPresenting() }
      if !flow.allows(shown) { wish.hide() }
    }

    // MARK: 走一步

    mutating func run(_ event: Event) {
      defer { normalize() }
      let shown = flow.state
      switch event {
      case .user(let next):
        guard !isBlocked else { return }
        user(act { $0.move(to: next) })
      case .hover:
        guard !isBlocked else { return }
        user(act { $0.expandByPointer(hovering: true) })
        wish.isBrief = rehide != 0
      case .dragBegan:
        guard !isBlocked, activity == .none || activity == .lent else { return }
        isDragging = true
        act { $0.expandForNow() }
        if flow.state != shown { wish.isTemporary = true }
      case .dragEnded: isDragging = false
      case .switchApp:
        act { $0.collapseSoon() }
        if shown != .collapsed { wish.expire() }
      case .rehide(let seconds):
        rehide = seconds
        act { $0.rehideChanged() }
        wish.restored = false
      case .restore:
        presenting = nil
        user(act { $0.restore() })
        wish.restored = true
      case .condition(let on): met = on
      case .display(let on): external = on
      case .presenting(let limit):
        presenting = limit
        if limit != nil { hide() }
      case .blocked(let on): isBlocked = on
      case .capturing(let on):
        // watchTick：没有 App 在用了先记下；刚开始用的全部展开
        guard on else {
          isCapturing = false
          return flow.captureEnded()
        }
        act { $0.expandForNow() }
        isCapturing = true
        if flow.state != shown { wish.isTemporary = true }
      case .appOpened(let next):
        guard !isBlocked else { return }
        // 只露几秒：不算用户要的
        if act({ $0.peek(at: next) }) { wish.move(to: next) }
        wish.user = .collapsed
      case .tick: tick()
      case .timer:
        // 菜单栏正有人用、正挪着借着、收不起来时，到点了也等着
        guard !isBlocked, !isBusy, !isDragging, !(isCapturing && !flow.captureDismissed) else {
          return
        }
        act { $0.timerFired() }
        wish.timeOut(rehide: rehide)
      case .errandBegan(let isLoan, let collapses):
        guard !isDragging else { return }
        if !isLoan { act { $0.finish() } }
        activity = .errand(flow.beginErrand(), isLoan: isLoan)
        if collapses, flow.state != .collapsed { act { $0.collapseForErrand() } }
      case .errandExpands:
        guard act({ $0.expandForErrand() }) else { return run(.errandEnded(false)) }
      case .errandEnded(let succeeded):
        guard case .errand(let errand, let isLoan) = activity else { return }
        activity = isLoan && !succeeded ? .lent : .none
        let returns = errand.mark == flow.count.changes
        act { $0.endErrand(errand, succeeded: succeeded) }
        if flow.state != .expandedAll { wish.isTemporary = false }
        // 挪着的时候演示模式开了：回不到原来那一步
        if returns, !flow.allows(errand.original.state) { wish.hide() }
      case .openBegan(let section):
        guard !isDragging, !isBlocked else { return }
        act { $0.finish() }
        activity = .none
        let next = MenuBarSections.revealing(section, from: flow.state)
        if let reveal = act({ $0.reveal(next) }) { activity = .opening(reveal, next) }
      case .openEnded(let pressed):
        guard case .opening(let reveal, _) = activity else { return }
        activity = pressed ? .lent : .none
        if pressed { flow.keep(reveal) } else { act { $0.drop(reveal) } }
      case .returned:
        act { $0.finish() }
        activity = .none
      }
    }

    /// 用户自己换了一步；演示模式拦着的不算
    private mutating func user(_ moved: Bool) {
      if moved { wish.move(to: flow.state) }
    }

    /// 每秒看一次：演示模式、条件、外接屏
    private mutating func tick() {
      if presenting != nil { hide() }
      let (met, external, isBusy) = (met, external, isBusy)
      act {
        $0.holdForConditions(
          met: met ? ["a"] : [], eligible: met && !isBusy ? ["a"] : [], isBusy: isBusy)
      }
      if !met {
        (wish.condition, wish.seen) = (false, false)
      } else if !isBusy, !wish.seen, !isBlocked, flow.allows(.expanded) {
        (wish.condition, wish.seen) = (true, true)
      }
      let shown = flow.state
      act { $0.holdForDisplay(external, isBusy: isBusy) }
      if external != wish.plugged {
        (wish.plugged, wish.display) = (external, external)
        // 拔掉：收到底
        if !external, shown != .collapsed { wish.expire() }
      }
    }

    /// 什么都不再做，等它自己了结：下一步是哪件事（前面的没有、什么都不变，才轮到后面的）
    var settling: [Event] {
      if isBlocked { return [.blocked(false)] }
      if isDragging { return [.dragEnded] }
      if isCapturing { return [.capturing(false)] }
      switch activity {
      case .errand: return [.errandEnded(true)]
      case .opening(_, let shown): return [.openEnded(flow.state == shown)]
      case .lent: return [.returned]
      case .none: return [.tick, .timer]
      }
    }
  }

  /// 哪几样放在一起走
  nonisolated struct Scope: OptionSet, Sendable, CustomTestStringConvertible {
    let rawValue: Int
    static let condition = Scope(rawValue: 1)
    static let display = Scope(rawValue: 2)
    static let presenting = Scope(rawValue: 4)
    static let blocked = Scope(rawValue: 8)
    /// 27：麦克风。没有条件、演示模式、挪图标、一键还原全露着那些
    static let capturing = Scope(rawValue: 16)
    static let everything: Scope = [.condition, .display, .presenting, .blocked]

    static var chosen: [Scope] {
      guard ProcessInfo.processInfo.environment["KITTY_MENUBAR_FLOW"] == nil else {
        return [.everything]
      }
      return [
        [.condition, .display], [.condition, .presenting], [.display, .presenting],
        [.condition, .blocked],
      ]
    }

    var testDescription: String {
      let names = ["条件", "外接屏", "演示模式", "收不起来", "麦克风"]
      return names.indices.filter { rawValue & 1 << $0 != 0 }.map { names[$0] }.joined(
        separator: " + ")
    }
  }

  /// 从刚装好、收着开始全走一遍；返回走过几处、停错的走法（最短的几条）
  private func explore(_ scope: Scope) -> (count: Int, wrong: [String]) {
    var worlds = [World()]
    var origins: [(from: Int, event: Event)?] = [nil]
    var indices = [worlds[0]: 0]
    /// 什么都不再做时接着到哪；停下了的是它自己
    var settlesTo: [Int] = []
    var wrong: [String] = []
    func path(to index: Int) -> String {
      var steps: [String] = []
      var index = index
      while let origin = origins[index] {
        steps.append("\(origin.event)")
        index = origin.from
      }
      return steps.reversed().joined(separator: " → ")
    }
    while settlesTo.count < worlds.count, wrong.count < 5 {
      let index = settlesTo.count
      let world = worlds[index]
      let settling = world.settling
      var next: [Event: Int] = [:]
      for event in world.events(in: scope) {
        var after = world
        after.run(event)
        let known = indices[after]
        if known == nil {
          indices[after] = worlds.count
          worlds.append(after)
          origins.append((index, event))
        }
        if settling.contains(event) { next[event] = known ?? worlds.count - 1 }
      }
      let moved = settling.firstNonNil { event in next[event].flatMap { $0 == index ? nil : $0 } }
      settlesTo.append(moved ?? index)
      let expected = world.wish.settled(rehide: world.rehide, limit: world.limit)
      if moved == nil, world.flow.state != expected {
        wrong.append("\(path(to: index))：停在 \(world.flow.state)，该停在 \(expected)")
      }
    }
    // 停不停得下来：0 没看过、1 正在这一趟里、2 停得下来
    var marks = [Int](repeating: 0, count: settlesTo.count)
    for start in settlesTo.indices where wrong.count < 5 {
      var trail: [Int] = []
      var index = start
      while index < marks.count, marks[index] == 0 {
        marks[index] = 1
        trail.append(index)
        index = settlesTo[index]
      }
      if index < marks.count, marks[index] == 1, settlesTo[index] != index {
        wrong.append("\(path(to: index))：停不下来")
      }
      for index in trail { marks[index] = 2 }
    }
    return (worlds.count, wrong)
  }

  @Test(arguments: Scope.chosen + [[.display, .capturing]]) func everyOrderSettlesRight(
    _ scope: Scope
  ) {
    let (count, wrong) = explore(scope)
    print("menubar-flow \(scope.testDescription)：\(count)")
    #expect(wrong.isEmpty, "\(wrong.joined(separator: "\n"))")
    #expect(count > 500)
  }
}
