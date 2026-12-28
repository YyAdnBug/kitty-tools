// 别的程序带按钮问你一句、把你点了哪个交回去（issue #113 第二步，2026-12-28 拍板，PLAN §10「外部的提问」）：问不问、排队、上岛、交回。
// 和 notify / activity 不同，不走公开网址：发网址的发完就走，没有地方交回。那个程序运行包里的小工具（kittytools ask）等着，
// 问题经套接字交过来（AskSocket：两头核对签名），结果只回给问的那条连接。
// **不管出什么事，都不能变成「点了第一个按钮」**：没点、到点、关掉、撤权、岛忙、锁屏、那头没了，回的都是「没有选择」。
// - 来源：起小工具的那个 App（AskSocket.sender），名单同 notify。带按钮另外允许一次（Source.asks）：以前答应的是「显示提示」。
// - 专注模式、锁屏、熄屏、切到别的用户时不问，当场回没有选择（专注模式的记进最近的提示）。
// - 一次一张，连正显示的最多 questionLimit 个；岛忙着（Island.holdsOutside）、有提醒挂着时排着，剩的时间不够看就不出了。
// - 用 Island.pin 挂着（同提醒）：别的提示来了先让，收起后换回来；提醒来了整个让出去，处理完再挂上。
// - 点下去的那一刻再核一遍：没过期、还允许着、那头还连着；交一次就作废（从 questions 里拿掉）。
// - 总开关关了、来源关掉 / 移除 / 「不再接收」、来源的 App 退出、小工具没了：当场收。
// 问的是什么只画在岛上、记进最近的提示（重开就没了），不写日志。

import AppKit
import OSLog

extension PublicLinks {
  /// 一问：从收到到交回去
  struct Question {
    let id = UUID()
    let wire: AskWire
    let sender: Sender
    let deadline: ContinuousClock.Instant
    /// 等着的那一头还连着没有
    let isAlive: () -> Bool
    /// 交回去；交出去了才是 true
    let reply: (AskWire.Answer) -> Bool
  }

  /// 挂在岛上用的名字（Island.pin）
  nonisolated static let pinOwner = "external-ask"
  /// 连正显示的，最多几问
  static let questionLimit = 3
  /// 剩不到这么久就不拿出来了（超时本来就短的按一半算）
  static let leastTime = Duration.seconds(5)

  /// 开始听（AppDelegate 启动完调一次；单测给临时的路径和核对办法）；之后跟着总开关起停
  func listen(
    at path: String = AppDelegate.supportDirectory.appending(path: AskWire.socketName).path,
    trusts: ((Data) -> Bool)? = nil
  ) {
    let tool = (Bundle.main.bundleIdentifier ?? "") + ".ask"
    socket = AskSocket(
      path: path, trusts: trusts ?? { LocalPeer.signed(auditToken: $0, as: tool) }
    ) { [weak self] wire, token, peer in
      guard let self, let pid = Self.pid(auditToken: token) else { return peer.hangUp() }
      let id = self.receive(
        wire, from: AskSocket.sender(above: pid), isAlive: { peer.isAlive },
        reply: { peer.reply($0) })
      peer.onGone = { [weak self] in id.map { self?.abandon($0) } }
    }
    if isOn { socket?.start() }
  }

  /// 收到一问；当场回掉的（没允许、排满了……）是 nil
  @discardableResult func receive(
    _ wire: AskWire, from sender: Sender, isAlive: @escaping () -> Bool = { true },
    reply: @escaping (AskWire.Answer) -> Bool
  ) -> UUID? {
    let source = source(sender.key)
    let focused = isFocused()
    let refusal: AskWire.Refusal? =
      if !isOn {
        .unavailable
      } else if Self.isBrowser(sender) || source?.allowed == false || source?.asks == false {
        .blocked
      } else if focused || !isAwake() || !Island.fitsCard(wire.title, wire.body) {
        .unavailable
      } else if questions.count >= Self.questionLimit
        // 每次的字都给成不一样的：同一句话连着问两遍是正常的（连着批准两条一样的命令），不能当成重复的丢掉
        || askThrottle.admit(sender.key, text: UUID().uuidString, at: .now) != .show
      {
        .busy
      } else {
        nil
      }
    note(sender)
    touch(sender)
    let question = Question(
      wire: wire, sender: sender, deadline: .now + .seconds(wire.timeout), isAlive: isAlive,
      reply: reply)
    if let refusal {
      _ = reply(.none(refusal))
      if focused, refusal == .unavailable { remember(question, .none(refusal)) }
      Log.links.info("\(sender.key) 提了一问，没出（\(refusal.rawValue)）")
      return nil
    }
    questions.append(question)
    Log.links.info(
      "\(sender.key) 提了一问，\(wire.buttons.count) 个按钮，现在 \(questions.count) 个")
    tend()
    keepTending()
    return question.id
  }

  /// 等着的那一头断开了：没有人要结果了
  func abandon(_ id: UUID) {
    guard let index = questions.firstIndex(where: { $0.id == id }) else { return }
    let question = questions.remove(at: index)
    if index == 0 { island?.unpin(owner: Self.pinOwner) }
    Log.links.info("\(question.sender.key) 不等了，收掉它的一问")
  }

  /// 看一遍：该作废的回掉，岛空着就把最前面那一问拿出来。收到、偏好变了时当场看，有问着的时候每半秒看一次
  func tend() {
    for question in questions {
      if let refusal = refusal(of: question) { finish(question.id, .none(refusal)) }
    }
    guard let island, let first = questions.first, island.pinOwner != Self.pinOwner else { return }
    if source(first.sender.key)?.asks == true {
      if !island.holdsOutside, island.pinOwner == nil { show(first, on: island) }
    } else {
      askForButtons(first, on: island)
    }
  }

  private func keepTending() {
    guard tending == nil else { return }
    tending = Task { [weak self] in
      while let self, !self.questions.isEmpty {
        try? await Task.sleep(for: .milliseconds(500))
        self.tend()
      }
      self?.tending = nil
    }
  }

  /// 这一问现在还算不算数；nil = 算。clicked：正要交出去的那一刻（岛上已经收了）
  private func refusal(of question: Question, clicked: Bool = false) -> AskWire.Refusal? {
    let source = source(question.sender.key)
    let isShown =
      clicked || (questions.first?.id == question.id && island?.pinOwner == Self.pinOwner)
    // 已经拿出来的必须还明明白白允许着：设置里移除了也算撤掉
    if !isOn || source?.allowed == false || source?.asks == false || isShown && source?.asks != true
    {
      return .blocked
    }
    let left = question.deadline - .now
    if left <= .zero { return .timeout }
    if !isAwake() { return .unavailable }
    guard !isShown else { return nil }
    if isFocused() { return .unavailable }
    return left < min(Self.leastTime, .seconds(question.wire.timeout) / 2) ? .timeout : nil
  }

  /// 交回去、收掉。先从名单里拿掉：再点一次、再到一次点都找不到它了
  private func finish(_ id: UUID, _ answer: AskWire.Answer) {
    guard let index = questions.firstIndex(where: { $0.id == id }) else { return }
    let question = questions.remove(at: index)
    let sent = question.reply(answer)
    if index == 0 { island?.unpin(owner: Self.pinOwner) }
    // 没交到那一头：对它来说就是没有选择
    remember(question, sent ? answer : .none(.unavailable))
    let result = if case .none(let refusal) = answer { refusal.rawValue } else { "clicked" }
    Log.links.info("\(question.sender.key) 的一问完了（\(sent ? result : "unsent")）")
  }

  /// 这些来源问着的都没有选择
  func withdraw(_ refusal: AskWire.Refusal = .blocked, where matches: (Sender) -> Bool) {
    for question in questions where matches(question.sender) {
      finish(question.id, .none(refusal))
    }
  }

  private func choose(_ id: UUID, _ index: Int) {
    guard let question = questions.first(where: { $0.id == id }) else { return }
    guard question.isAlive() else { return abandon(id) }
    finish(id, refusal(of: question, clicked: true).map(AskWire.Answer.none) ?? .button(index))
  }

  // MARK: 岛上

  private func show(_ question: Question, on island: Island) {
    let id = question.id
    let name = question.sender.name
    var content = Island.Content(
      title: name.map { "「\($0)」在问你" } ?? "命令行程序在问你",
      detail:
        "\([question.wire.title, question.wire.body].compactMap { $0 }.joined(separator: "\n"))",
      tone: .info, symbol: "questionmark.bubble.fill", leading: .source(icon(of: question.sender)))
    content.question = Island.Question(
      id: id, title: question.wire.title, body: question.wire.body)
    content.origin = Island.Origin(name: name, key: question.sender.key)
    island.pin(
      content,
      actions: question.wire.buttons.enumerated().map { index, text in
        Island.Action("\(text)") { [weak self] in self?.choose(id, index) }
      }, owner: Self.pinOwner,
      onClose: { [weak self] in self?.finish(id, .none(.closed)) })
  }

  /// 第一次带按钮：单独问一次。没点、关掉了 = 这个来源排着的都没有选择，下次再问
  private func askForButtons(_ question: Question, on island: Island) {
    let sender = question.sender
    if let open = prompt {
      // 正问着（也可能是别的来源、或者问的是「想显示提示」），或者还排着没出来
      let waiting =
        open.shown.map { $0 == island.content || $0 == island.pending?.content }
        ?? (Date.now.timeIntervalSince(open.at) < Self.holdTime)
      if waiting { return }
      // 问过了、没答就没了。被别的提示换走的（岛上是别的东西）再问一次
      if open.forButtons, open.sender.key == sender.key, island.content == nil {
        let expired =
          Date.now.timeIntervalSince(open.at) >= (open.shown?.dwell ?? Self.askTime) - 1
        dropPrompt()
        withdraw(expired ? .timeout : .closed) { $0.key == sender.key }
        return
      }
    }
    guard !island.holdsOutside, island.pinOwner == nil else { return }
    let left = (question.deadline - .now) / .seconds(1)
    let content = promptContent(
      sender.name.map { "「\($0)」想用按钮问你" } ?? "命令行程序想用按钮问你", dwell: min(left, Self.askTime))
    promptForButtons(sender, content)
  }

  /// 记进最近的提示：它问的那句，和你点了哪个
  private func remember(_ question: Question, _ answer: AskWire.Answer) {
    let detail: LocalizedStringResource =
      if case .button(let index) = answer {
        "点了「\(question.wire.buttons[index])」"
      } else { "没有选择" }
    var content = Island.Content(
      title: "\(question.wire.title)", detail: detail, tone: .info,
      symbol: "questionmark.bubble.fill", leading: .source(icon(of: question.sender)))
    content.origin = Island.Origin(name: question.sender.name, key: question.sender.key)
    island?.remember(content, actions: [])
  }
}
