// 剪贴板的粘贴队列（第七轮体检 N9，2026-12，拍板页 https://claude.ai/artifact/CpwoY1E25m6H5HqCi2c1JG「全部按推荐」；PLAN §10
// 「第七轮体检新功能」N9）：剪贴板面板里多选几条、⌘K「排成队列」，之后在别的 App 里每按一次 ⌘V 粘下一条。
// 这里是纯状态（条目、剪贴板里现在是第几条、前进、什么时候停），配单测 PasteQueueTests；写剪贴板、刘海岛、菜单栏角标、
// 听 ⌘V 在 App/AppDelegate+PasteQueue.swift。
// - 条目按排队那一刻备好（ClipboardPanelModel.queue：和粘贴同一个 payload——片段展开、{clipboard} 取排队前的剪贴板、带不带
//   格式看「默认粘贴为纯文本」），之后不再读历史：排着时删了那一条照样粘得出来
// - 剪贴板里一直是「下一次 ⌘V 会粘的那一条」：开始时写第一条；认出一次粘贴（paste）等目标 App 读完（readDelay）再 settle 换下一条；
//   最后一条粘完就结束，剪贴板留着最后一条（不清空）
// - 剪贴板被别人换了（written 对不上：用户自己复制了别的）就停，不拿下一条把用户刚复制的冲掉；Kitty 自己借了剪贴板又原样放回的
//   （划词 ⌘C 取词、片段展开：Paster.restored）不算，认放回后的那个 changeCount（adopt）
// - 一条一条粘，{cursor} 不挪光标（不发 ←）
// ponytail: 图片条目排队那一刻整份 PNG 读进内存、排着期间一直占着（十张大截图几十 MB），粘完 / 停就放掉；要省再改成写剪贴板
// 那一刻才读（读不到的跳过并说一声）

import AppKit

struct PasteQueue {
  /// 一条：写进剪贴板的样子 + 岛上写的摘要（ClipItem.title）
  struct Entry {
    var items: [NSPasteboardItem]
    var title: String
  }

  /// 等完了怎么办
  enum Step: Equatable {
    /// 换上了下一条（index 已经往后挪）：把 current 写进剪贴板
    case next
    /// 刚粘的是最后一条：结束，剪贴板留着它
    case finished
    /// 剪贴板被别人换了：停
    case interrupted
  }

  /// 认出 ⌘V 之后等多久再换下一条：目标 App 收到 ⌘V 才去读剪贴板，换早了它读到的是下一条。
  /// ponytail: 照片段展开借剪贴板的经验（0 ms 就换读到的是新的，50 ms 实测够，留余量取 300 ms）；这 300 ms 里再按的 ⌘V
  /// 粘的还是这一条（不算第二次）。真有 App 读得更慢再按它加长
  static let readDelay = Duration.milliseconds(300)

  /// 同一个队列（停了再排一个，晚到的等待认得出不是它）
  let id = UUID()
  let entries: [Entry]
  /// 剪贴板里现在是第几条（从 0 数）
  private(set) var index = 0
  /// 写进剪贴板之后的 changeCount：之后剪贴板变了、又不是我们写的，就是别人换了
  var written: Int
  /// 认出了一次粘贴、正等目标 App 读完：这期间再来的 ⌘V 不算
  private(set) var isSettling = false

  init(_ entries: [Entry], written: Int = -1) {
    self.entries = entries
    self.written = written
  }

  var current: Entry { entries[index] }

  /// 「2 / 5」（剪贴板里是第几条 / 一共几条）：岛上、菜单栏悬停提示里写
  var position: String { "\(index + 1) / \(entries.count)" }

  /// 还剩几条没粘（含剪贴板里这一条）：菜单栏角标上的数字
  var remaining: Int { entries.count - index }

  /// 粘出去了一次（拦截认出的 ⌘V，或「粘贴下一条」自己发的）：要等目标 App 读完就 true；已经在等的 false（连着按的第二下
  /// 粘的还是这一条，不往后挪两条）
  mutating func paste() -> Bool {
    guard !isSettling else { return false }
    isSettling = true
    return true
  }

  /// 等完了（changeCount：剪贴板此刻的）：还是我们写的那一份就往后挪一条；没有下一条了是 finished；被别人换了是 interrupted
  mutating func settle(changeCount: Int) -> Step {
    isSettling = false
    guard changeCount == written else { return .interrupted }
    guard index + 1 < entries.count else { return .finished }
    index += 1
    return .next
  }

  /// Kitty 借过剪贴板又原样放回（restored：snapshot 那一刻是我们写的这一份、放回成了 changeCount）：还是这一条，认放回后的那个
  mutating func adopt(restored: (from: Int, to: Int)?, changeCount: Int) {
    if let restored, restored.from == written, restored.to == changeCount { written = changeCount }
  }

  /// 岛上那一条：「粘贴队列 2 / 5」+ 下一次 ⌘V 会粘的那条的摘要（hint 给了就写它：开始时说怎么用）。
  /// 截图自检直接拿它摆岛
  func notice(hint: LocalizedStringResource? = nil) -> Island.Content {
    Island.Content(
      title: "粘贴队列 \(position)", detail: hint ?? "\(Island.excerpt(current.title))",
      tone: .info, symbol: Self.symbol, leading: .tone)
  }

  /// 岛上、⌘K 那一行的符号
  static let symbol = "list.number"
}
